using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

// Wc3HeroModelConverter reads geosets, skin groups and node tracks to bake WC3 hero models into FBX.
[assembly: InternalsVisibleTo("Fbt.Tools")]

namespace Fbt.Vfx
{
    public static class MdxPath
    {
        public static string Normalize(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return string.Empty;
            return path.Trim().Replace('\\', '/').ToLowerInvariant();
        }

        public static string StripExtension(string path)
        {
            string norm = Normalize(path);
            if (norm.Length == 0) return norm;
            int lastSlash = norm.LastIndexOf('/');
            int lastDot = norm.LastIndexOf('.');
            return lastDot > lastSlash ? norm.Substring(0, lastDot) : norm;
        }

        public static bool IsMdx(string path) =>
            !string.IsNullOrWhiteSpace(path) && path.Trim().EndsWith(".mdx", StringComparison.OrdinalIgnoreCase);
    }

    public enum MdxFilterMode : byte
    {
        None = 0,
        Transparent = 1,
        Blend = 2,
        Additive = 3,
        AddAlpha = 4,
        Modulate = 5,
        Modulate2x = 6,
        AlphaKey = 7,
    }

    [Flags]
    public enum MdxShadingFlags : uint
    {
        None = 0,
        Unshaded = 1,
        SphereEnvMap = 2,
        TwoSided = 16,
        Unfogged = 32,
        NoDepthTest = 64,
        NoDepthSet = 128,
    }

    [Flags]
    public enum MdxTextureFlags : uint
    {
        None = 0,
        WrapWidth = 1,
        WrapHeight = 2,
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Wc3Vertex
    {
        public Vector3 Position; // Source space (game units, X forward, Y left, Z up)
        public Vector3 Normal;   // Source space unit normal
        public Vector2 Uv;       // WC3 UV (v = 0 at top)
        public Vector4 Color;    // sRGB RGBA (0..1)
    }

    public struct Wc3DrawCommand
    {
        public string TexturePath;          // Normalized texture stem without extension, e.g. "textures/genericglow2c"
        public MdxTextureFlags TextureFlags;
        public MdxFilterMode FilterMode;
        public MdxShadingFlags Shading;
        public bool IsEmitter;              // True for PRE2/RIBB draws (never treated as opaque)
        public bool IsIndexedQuads;         // True when vertices hold 4-vertex indexed quads [TL, TR, BL, BR]
        public int GeosetIndex;             // Geoset index into MdxDefinition.Geosets when IsIndexedGeoset is true
        public int IndexCount;              // > 0 when vertices hold unique geoset vertices [0..VertexCount-1] drawn via static geoset index buffer
        public int PriorityPlane;
        public int VertexStart;
        public int VertexCount;

        public bool IsIndexedGeoset => IndexCount > 0;
        public bool IsOpaque => !IsEmitter && FilterMode <= MdxFilterMode.Transparent;

        public static int CompareSortOrder(in Wc3DrawCommand a, int indexA, in Wc3DrawCommand b, int indexB)
        {
            bool opA = a.IsOpaque, opB = b.IsOpaque;
            if (opA != opB) return opA ? -1 : 1;
            if (opA) return indexA.CompareTo(indexB);
            int c = a.PriorityPlane.CompareTo(b.PriorityPlane);
            if (c != 0) return c;
            c = TranslucentSubOrder(in a).CompareTo(TranslucentSubOrder(in b));
            return c != 0 ? c : indexA.CompareTo(indexB);
        }

        // Matches mdx-m3-viewer setupgroups.ts (934be23): within equal PriorityPlane, translucent geosets
        // sort by FilterMode before emitters while emitters (PRE2/RIBB) preserve authored file order.
        static int TranslucentSubOrder(in Wc3DrawCommand cmd) => cmd.IsEmitter ? 100 : (int)cmd.FilterMode;
    }

    public sealed class MdxSequence
    {
        public string Name;
        public int StartFrame;
        public int EndFrame;
        public bool NonLooping;
        public float MoveSpeed;
        public int Rarity;
        public Vector3 MinimumExtent;
        public Vector3 MaximumExtent;
        public float BoundsRadius;
    }

    public sealed class MdxTexture
    {
        public int ReplaceableId;
        public string Image;
        public string NormalizedStem;
        public MdxTextureFlags Flags;
    }

    public sealed class MdxDefinition
    {
        public string Path { get; }
        public int Version { get; }
        public string ModelName { get; }
        public Vector3 MinimumExtent { get; }
        public Vector3 MaximumExtent { get; }
        public float BoundsRadius { get; }
        public int BlendTime { get; }
        public IReadOnlyList<MdxSequence> Sequences { get; }
        public IReadOnlyList<int> GlobalSequences { get; }
        public IReadOnlyList<MdxTexture> Textures { get; }
        public IReadOnlyList<string> UnsupportedChunks { get; }
        public int GeosetCount => Geosets.Length;
        public int TotalGeosetVertices { get; }
        public int ParticleEmitter2Count => ParticleEmitters2.Length;
        public int RibbonEmitterCount => RibbonEmitters.Length;

        internal readonly MdxMaterial[] Materials;
        internal readonly MdxTextureAnim[] TextureAnims;
        internal readonly MdxGeoset[] Geosets;
        internal readonly MdxGeosetAnim[] GeosetAnimsByGeoset;
        internal readonly MdxNode[] NodesById;
        internal readonly int[] NodeEvalOrder;
        internal readonly bool[] NodeBillboardAffected;
        public bool HasBillboardedNodes { get; }
        public readonly bool HasSoftFadeMaterial;
        internal readonly MdxParticleEmitter2[] ParticleEmitters2;
        internal readonly MdxRibbonEmitter[] RibbonEmitters;
        internal readonly int BirthSequenceIndex;
        internal readonly int StandSequenceIndex;
        internal readonly int DeathSequenceIndex;

        internal MdxDefinition(
            string path,
            int version,
            string modelName,
            Vector3 minExtent,
            Vector3 maxExtent,
            float boundsRadius,
            int blendTime,
            MdxSequence[] sequences,
            int[] globalSequences,
            MdxTexture[] textures,
            string[] unsupportedChunks,
            MdxMaterial[] materials,
            MdxTextureAnim[] textureAnims,
            MdxGeoset[] geosets,
            MdxGeosetAnim[] geosetAnimsByGeoset,
            MdxNode[] nodesById,
            int[] nodeEvalOrder,
            bool hasBillboardedNodes,
            MdxParticleEmitter2[] particleEmitters2,
            MdxRibbonEmitter[] ribbonEmitters,
            int birthSeq,
            int standSeq,
            int deathSeq)
        {
            Path = MdxPath.Normalize(path);
            Version = version;
            ModelName = modelName ?? string.Empty;
            MinimumExtent = minExtent;
            MaximumExtent = maxExtent;
            BoundsRadius = boundsRadius;
            BlendTime = blendTime;
            Sequences = sequences;
            GlobalSequences = globalSequences;
            Textures = textures;
            UnsupportedChunks = unsupportedChunks;
            Materials = materials;
            TextureAnims = textureAnims;
            Geosets = geosets;
            GeosetAnimsByGeoset = geosetAnimsByGeoset;
            NodesById = nodesById;
            NodeEvalOrder = nodeEvalOrder;
            HasBillboardedNodes = hasBillboardedNodes;
            ParticleEmitters2 = particleEmitters2;
            RibbonEmitters = ribbonEmitters;
            BirthSequenceIndex = birthSeq;
            StandSequenceIndex = standSeq;
            DeathSequenceIndex = deathSeq;
            HasSoftFadeMaterial = ComputeHasSoftFadeMaterial(geosets, materials, particleEmitters2, ribbonEmitters);
            int totalGeoVerts = 0;
            for (int i = 0; i < geosets.Length; i++) totalGeoVerts += geosets[i].Vertices.Length;
            TotalGeosetVertices = totalGeoVerts;
            if (hasBillboardedNodes && nodesById.Length > 0)
            {
                const MdxNodeFlags bbMask = MdxNodeFlags.Billboarded | MdxNodeFlags.BillboardedLockX
                    | MdxNodeFlags.BillboardedLockY | MdxNodeFlags.BillboardedLockZ;
                var affected = new bool[nodesById.Length];
                for (int i = 0; i < nodeEvalOrder.Length; i++)
                {
                    int id = nodeEvalOrder[i];
                    var node = nodesById[id];
                    bool parentBb = (uint)node.ParentId < (uint)affected.Length && affected[node.ParentId];
                    affected[id] = parentBb || (node.Flags & bbMask) != 0;
                }
                NodeBillboardAffected = affected;
            }
            else
            {
                NodeBillboardAffected = Array.Empty<bool>();
            }
        }

        /// <summary>Builds reflected triangle indices (i0, i2, i1) for geoset <paramref name="geosetIndex"/> when indexing reduces vertex count, or null.</summary>
        public uint[] BuildGeosetIndices(int geosetIndex)
        {
            if ((uint)geosetIndex >= (uint)Geosets.Length) return null;
            var g = Geosets[geosetIndex];
            int vLen = g.Vertices.Length;
            int triIndices = (g.Faces.Length / 3) * 3;
            if (vLen == 0 || triIndices < 3 || vLen >= triIndices) return null;
            var indices = new uint[triIndices];
            var faces = g.Faces;
            for (int f = 0; f < triIndices; f += 3)
            {
                uint i0 = faces[f], i1 = faces[f + 2], i2 = faces[f + 1];
                indices[f] = i0 < (uint)vLen ? i0 : 0u;
                indices[f + 1] = i1 < (uint)vLen ? i1 : 0u;
                indices[f + 2] = i2 < (uint)vLen ? i2 : 0u;
            }
            return indices;
        }

        static bool LayerTriggersSoftFade(MdxFilterMode filterMode, MdxShadingFlags shading) =>
            (shading & MdxShadingFlags.NoDepthTest) == 0
            && (filterMode == MdxFilterMode.Blend || filterMode == MdxFilterMode.Additive || filterMode == MdxFilterMode.AddAlpha);

        static bool ComputeHasSoftFadeMaterial(
            MdxGeoset[] geosets, MdxMaterial[] materials, MdxParticleEmitter2[] particleEmitters2, MdxRibbonEmitter[] ribbonEmitters)
        {
            for (int i = 0; i < geosets.Length; i++)
            {
                int matId = geosets[i].MaterialId;
                if ((uint)matId >= (uint)materials.Length) continue;
                var layers = materials[matId].Layers;
                for (int l = 0; l < layers.Length; l++)
                    if (LayerTriggersSoftFade(layers[l].FilterMode, layers[l].Shading)) return true;
            }
            for (int i = 0; i < particleEmitters2.Length; i++)
                if (LayerTriggersSoftFade(MapPre2FilterMode(particleEmitters2[i].FilterMode), MdxShadingFlags.None)) return true;
            for (int i = 0; i < ribbonEmitters.Length; i++)
            {
                int matId = ribbonEmitters[i].MaterialId;
                if ((uint)matId >= (uint)materials.Length) continue;
                var layers = materials[matId].Layers;
                for (int l = 0; l < layers.Length; l++)
                    if (LayerTriggersSoftFade(layers[l].FilterMode, layers[l].Shading)) return true;
            }
            return false;
        }

        internal static MdxFilterMode MapPre2FilterMode(int filterMode) => filterMode switch
        {
            0 => MdxFilterMode.Blend,
            1 => MdxFilterMode.AddAlpha, // WC3 PRE2 Additive uses SRC_ALPHA, ONE so Alpha[0..2] fades particles out.
            2 => MdxFilterMode.Modulate,
            3 => MdxFilterMode.Modulate2x,
            4 => MdxFilterMode.AlphaKey,
            _ => MdxFilterMode.Blend,
        };

        internal static MdxShadingFlags MapPre2Shading(MdxNodeFlags nodeFlags)
        {
            MdxShadingFlags shading = MdxShadingFlags.TwoSided | MdxShadingFlags.Unshaded | MdxShadingFlags.NoDepthSet;
            if ((nodeFlags & MdxNodeFlags.Unfogged) != 0) shading |= MdxShadingFlags.Unfogged;
            return shading;
        }

        /// <summary>Appends every distinct (FilterMode, Shading) material pair authored across geosets and emitters.</summary>
        public void CollectMaterialKeys(List<(MdxFilterMode FilterMode, MdxShadingFlags Shading)> into)
        {
            if (into == null) return;
            static void AddUnique(List<(MdxFilterMode FilterMode, MdxShadingFlags Shading)> list, MdxFilterMode fm, MdxShadingFlags sh)
            {
                for (int i = 0; i < list.Count; i++)
                    if (list[i].FilterMode == fm && list[i].Shading == sh) return;
                list.Add((fm, sh));
            }
            for (int i = 0; i < Geosets.Length; i++)
            {
                var g = Geosets[i];
                if (g.Faces.Length < 3 || g.Vertices.Length == 0 || (uint)g.MaterialId >= (uint)Materials.Length) continue;
                var layers = Materials[g.MaterialId].Layers;
                for (int l = 0; l < layers.Length; l++)
                    AddUnique(into, layers[l].FilterMode, layers[l].Shading);
            }
            for (int i = 0; i < ParticleEmitters2.Length; i++)
            {
                var pe = ParticleEmitters2[i];
                if (!pe.EmitsHead && !pe.EmitsTail) continue;
                AddUnique(into, MapPre2FilterMode(pe.FilterMode), MapPre2Shading(pe.Node.Flags));
            }
            for (int i = 0; i < RibbonEmitters.Length; i++)
            {
                int matId = RibbonEmitters[i].MaterialId;
                if ((uint)matId >= (uint)Materials.Length) continue;
                var layers = Materials[matId].Layers;
                for (int l = 0; l < layers.Length; l++)
                    AddUnique(into, layers[l].FilterMode, layers[l].Shading | MdxShadingFlags.TwoSided);
            }
        }

        public static MdxDefinition Parse(string path, byte[] data) => MdxParser.Parse(path, data);
    }

    internal enum MdxLineType : byte
    {
        DontInterp = 0,
        Linear = 1,
        Hermite = 2,
        Bezier = 3,
    }

    [Flags]
    internal enum MdxNodeFlags : uint
    {
        None = 0,
        DontInheritTranslation = 1,
        DontInheritScaling = 2,
        DontInheritRotation = 4,
        Billboarded = 8,
        BillboardedLockX = 16,
        BillboardedLockY = 32,
        BillboardedLockZ = 64,
        CameraAnchored = 128,
        Bone = 256,
        Light = 512,
        EventObject = 1024,
        Attachment = 2048,
        ParticleEmitter = 4096,
        CollisionShape = 8192,
        RibbonEmitter = 16384,
        Unshaded = 32768,
        SortPrimsFarZ = 65536,
        LineEmitter = 131072,
        Unfogged = 262144,
        ModelSpace = 524288,
        XYQuad = 1048576,
        Head = 2097152,
        Tail = 4194304,
    }

    internal sealed class MdxMaterial
    {
        public int PriorityPlane;
        public int RenderMode;
        public MdxLayer[] Layers;
    }

    internal sealed class MdxLayer
    {
        public MdxFilterMode FilterMode;
        public MdxShadingFlags Shading;
        public int TextureId;
        public int TVertexAnimId = -1;
        public int CoordId;
        public float Alpha = 1f;
        public MdxTrack<int> TextureIdTrack;
        public MdxTrack<float> AlphaTrack;
    }

    internal sealed class MdxTextureAnim
    {
        public MdxTrack<Vector3> Translation;
        public MdxTrack<Quaternion> Rotation;
        public MdxTrack<Vector3> Scaling;
    }

    internal sealed class MdxGeoset
    {
        public Vector3[] Vertices;
        public Vector3[] Normals;
        public ushort[] Faces;
        public byte[] VertexGroup;
        public int[][] Groups;
        public int[] UniqueBones = Array.Empty<int>();
        public Vector2[][] UvSets;
        public int MaterialId;
        public Vector3 MinimumExtent;
        public Vector3 MaximumExtent;
        public float BoundsRadius;
        public Vector3 VertexMin;
        public Vector3 VertexMax;
        public bool HasVertexBounds;
    }

    internal sealed class MdxGeosetAnim
    {
        public float Alpha = 1f;
        public int Flags;
        public Vector3 Color = Vector3.One;
        public int GeosetId = -1;
        public MdxTrack<float> AlphaTrack;
        public MdxTrack<Vector3> ColorTrack;
    }

    internal sealed class MdxNode
    {
        public string Name;
        public int ObjectId = -1;
        public int ParentId = -1;
        public MdxNodeFlags Flags;
        public Vector3 PivotPoint;
        public MdxTrack<Vector3> Translation;
        public MdxTrack<Quaternion> Rotation;
        public MdxTrack<Vector3> Scaling;
        public int GeosetId = -1;
        public int GeosetAnimId = -1;
    }

    internal struct MdxUvAnim
    {
        public int Start;
        public int End;
        public int Repeat;
    }

    internal sealed class MdxParticleEmitter2
    {
        public MdxNode Node;
        public float Speed;
        public float Variation;
        public float Latitude;
        public float Gravity;
        public float LifeSpan;
        public float EmissionRate;
        public float Width;
        public float Length;
        public int FilterMode;
        public int Rows = 1;
        public int Columns = 1;
        public bool EmitsHead;
        public bool EmitsTail;
        public float TailLength;
        public float Time = 0.5f;
        public Vector3 SegColor0, SegColor1, SegColor2;
        public byte Alpha0, Alpha1, Alpha2;
        public float Scale0, Scale1, Scale2;
        public MdxUvAnim LifeSpanUvAnim;
        public MdxUvAnim DecayUvAnim;
        public MdxUvAnim TailUvAnim;
        public MdxUvAnim TailDecayUvAnim;
        public int TextureId = -1;
        public bool Squirt;
        public int PriorityPlane;
        public int ReplaceableId;
        public MdxTrack<float> VisibilityTrack;
        public MdxTrack<float> EmissionRateTrack;
        public MdxTrack<float> WidthTrack;
        public MdxTrack<float> LengthTrack;
        public MdxTrack<float> SpeedTrack;
        public MdxTrack<float> LatitudeTrack;
        public MdxTrack<float> GravityTrack;
        public MdxTrack<float> VariationTrack;
    }

    internal sealed class MdxRibbonEmitter
    {
        public MdxNode Node;
        public float HeightAbove;
        public float HeightBelow;
        public float Alpha = 1f;
        public Vector3 Color = Vector3.One;
        public float LifeSpan;
        public int TextureSlot;
        public int EmissionRate;
        public int Rows = 1;
        public int Columns = 1;
        public int MaterialId = -1;
        public float Gravity;
        public MdxTrack<float> VisibilityTrack;
        public MdxTrack<float> HeightAboveTrack;
        public MdxTrack<float> HeightBelowTrack;
        public MdxTrack<float> AlphaTrack;
        public MdxTrack<Vector3> ColorTrack;
        public MdxTrack<int> TextureSlotTrack;
    }
}
