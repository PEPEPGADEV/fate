using System;
using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Vfx
{
    /// <summary>One trail (VRF RenderTrails.TrailInstance); the shader expands it into its four corners.</summary>
    public struct TrailInstance
    {
        /// <summary>Ribbon centre, and the tail's alpha before any fade in w.</summary>
        public Vector4 CenterTailAlpha;
        /// <summary>Colour before either end's colour scale, and the head's alpha in w.</summary>
        public Vector4 ColorHead;
        public Vector2 UvCrop;
        /// <summary>Across the ribbon, the head's half width in w.</summary>
        public Vector4 AxisU;
        /// <summary>Along the ribbon, already halved, the tail's half width in w.</summary>
        public Vector4 AxisV;
        public Vector4 SheetInputs;
        public Vector2 Sequences;
        public Vector3 FacingAxis;
    }

    /// <summary>One rope corner (VRF SpritecardVertex); four per quad, triangles 0-1-2 and 0-2-3.</summary>
    public struct RopeVertex
    {
        public Vector3 Position;
        public Vector4 Color;
        public Vector4 SheetInputs;
        /// <summary>The card corner in xy and the rope's V before it is mapped to the texture in z.</summary>
        public Vector3 CornerV;
        public Vector4 RotationRadius;
        public Vector3 WidthAxis;
        public Vector3 FacingAxis;
        public Vector2 SegmentAlphaRadius;
    }

    /// <summary>C_OP_RenderTrails (VRF RenderTrails): each particle stretched back along its motion.</summary>
    public sealed class RenderTrails : SpriteCard
    {
        readonly bool enableFadingAndClamping, usesVerletDelta, flipUvByPitchYaw, ignoreDeltaTime, appliesVisibility;
        readonly float minSize, maxSize, maxLength, minLength, lengthScale, lengthFadeInTime, constrainRadiusToLengthRatio, forwardShift;
        readonly FloatInput startFadeSize, endFadeSize, headRadiusTaper, tailRadiusTaper, headAlphaScale, tailAlphaScale;
        readonly VectorInput headColorScale, tailColorScale;
        readonly ParticleOrientation orientation;
        readonly Field prevPositionSource, horizontalCropField, verticalCropField;
        sealed class TrailState : IReusableState
        {
            public Vector3 HeadColor = Vector3.One, TailColor = Vector3.One;
            public float[] Inputs;
            public int CachedCount = -1;
            public void Reset() { HeadColor = TailColor = Vector3.One; CachedCount = -1; }
        }

        public RenderTrails(Kv kv, int behaviorVersion) : base(kv, "materials/particle/base_trail.vtex")
        {
            orientation = kv.Enum("m_nOrientationType", ParticleOrientation.PARTICLE_ORIENTATION_SCREEN_ALIGNED);
            maxLength = kv.Float("m_flMaxLength", 2000f);
            minLength = kv.Float("m_flMinLength");
            lengthScale = kv.Float("m_flLengthScale", 1f);
            lengthFadeInTime = kv.Float("m_flLengthFadeInTime");
            ignoreDeltaTime = kv.Bool("m_bIgnoreDT");
            constrainRadiusToLengthRatio = kv.Float("m_flConstrainRadiusToLengthRatio", 1f);
            forwardShift = kv.Float("m_flForwardShift");
            enableFadingAndClamping = kv.Bool("m_bEnableFadingAndClamping");
            minSize = kv.Float("m_flMinSize");
            maxSize = kv.Float("m_flMaxSize", 2000f);
            startFadeSize = kv.FloatInput("m_flStartFadeSize", 1000f);
            endFadeSize = kv.FloatInput("m_flEndFadeSize", 2000f);
            prevPositionSource = kv.Field("m_nPrevPntSource", Field.PositionPrevious);
            usesVerletDelta = prevPositionSource == Field.PositionPrevious;
            if ((int)prevPositionSource < 0 || !Fields.IsVector(prevPositionSource)) prevPositionSource = Field.PositionPrevious;
            flipUvByPitchYaw = kv.Bool("m_bFlipUVBasedOnPitchYaw");
            horizontalCropField = kv.Field("m_nHorizCropField", Field.NoneDisabled);
            verticalCropField = kv.Field("m_nVertCropField", Field.NoneDisabled);
            headRadiusTaper = kv.FloatInput("m_flRadiusHeadTaper", 1f);
            tailRadiusTaper = kv.FloatInput("m_flRadiusTaper", 1f);
            headAlphaScale = kv.FloatInput("m_flHeadAlphaScale", 1f);
            tailAlphaScale = kv.FloatInput("m_flTailAlphaScale", 1f);
            headColorScale = kv.VectorInput("m_vecHeadColorScale", Vector3.One);
            tailColorScale = kv.VectorInput("m_vecTailColorScale", Vector3.One);
            appliesVisibility = behaviorVersion >= 11;
            if (!startFadeSize.IsLiteral || !endFadeSize.IsLiteral) DynamicUniforms |= DynamicUniformFlags.SizeBounds;
            if (!headColorScale.IsLiteral || !tailColorScale.IsLiteral) DynamicUniforms |= DynamicUniformFlags.TrailColors;
            HasStaticUniforms = DynamicUniforms == DynamicUniformFlags.None;
        }

        static float CropScale(ParticleSystem s, Field f, int i) =>
            !Fields.IsScalar(f) ? 1f : 1f - (int)(Math.Clamp(s.Particles.Floats(f)[i] * 0.5f, 0f, 1f) * 255f) / 255f;

        internal override void InitState(ParticleSystem s) => EvaluateTrailInputs(s, s.State<TrailState>(this));
        public override void Restart(ParticleSystem s) => EvaluateTrailInputs(s, s.State<TrailState>(this));
        public override void InitializeParticles(ParticleSystem s, int first) => EvaluateTrailInputs(s, s.State<TrailState>(this));
        public override void Simulate(ParticleSystem s) => EvaluateTrailInputs(s, s.State<TrailState>(this));

        void EvaluateTrailInputs(ParticleSystem s, TrailState tst)
        {
            int count = s.Particles.Count;
            if (count > 0)
            {
                if (tst.Inputs == null || tst.Inputs.Length < count * 4)
                {
                    int cap = tst.Inputs == null || tst.Inputs.Length == 0 ? 64 : tst.Inputs.Length * 2;
                    while (cap < count * 4) cap *= 2;
                    tst.Inputs = new float[cap];
                }
                var buf = tst.Inputs;
                for (int i = 0; i < count; i++) buf[i] = tailRadiusTaper.Eval(s, i);
                for (int i = 0; i < count; i++) buf[count + i] = headRadiusTaper.Eval(s, i);
                tst.TailColor = tailColorScale.Eval(s);
                for (int i = 0; i < count; i++) buf[count * 2 + i] = tailAlphaScale.Eval(s, i);
                tst.HeadColor = headColorScale.Eval(s);
                for (int i = 0; i < count; i++) buf[count * 3 + i] = headAlphaScale.Eval(s, i);
            }
            else { tst.TailColor = tailColorScale.Eval(s); tst.HeadColor = headColorScale.Eval(s); }
            tst.CachedCount = count;
        }

        public float MaxLength => maxLength;

        /// <summary>VRF RenderTrails.UpdateVertices.</summary>
        public void Fill(ParticleSystem s, RenderContext ctx, List<TrailInstance> into) { into.Clear(); FillAppend(s, ctx, into); }

        public void FillAppend(ParticleSystem s, RenderContext ctx, List<TrailInstance> into)
        {
            var camera = ctx.Camera;
            var scales = EvaluateScales(s, ctx, appliesVisibility);
            if (scales.Radius == 0f) return;
            float radiusScale = scales.Radius < 0f ? 1f : scales.Radius;
            float oneOverDt = ignoreDeltaTime || !usesVerletDelta || s.FrameTime == 0f ? 1f : 1f / s.FrameTime;
            var b = s.Particles;
            int count = b.Count;
            if (count == 0) return;
            int needed = into.Count + count;
            if (into.Capacity < needed)
            {
                int cap = Math.Max(into.Capacity, 64);
                while (cap < needed) cap *= 2;
                into.Capacity = cap;
            }
            bool sorted = SortsByDistance && count > 1;
            var order = sorted ? SortBackToFront(s, camera.Location) : null;
            int oTailTaper = 0, oHeadTaper = count, oTailAlpha = count * 2, oHeadAlpha = count * 3;
            s.TryState<TrailState>(this, out var tst);
            float[] scratch;
            if (tst != null && tst.CachedCount == count && (count == 0 || tst.Inputs != null)) scratch = tst.Inputs;
            else
            {
                // Single-thread fallback when Fill is called without Step/InitializeParticles (e.g. direct unit test).
                scratch = PMath.FloatScratch(count * 4);
                for (int i = 0; i < count; i++) scratch[oTailTaper + i] = tailRadiusTaper.Eval(s, i);
                for (int i = 0; i < count; i++) scratch[oHeadTaper + i] = headRadiusTaper.Eval(s, i);
                var tailCol = tailColorScale.Eval(s);
                for (int i = 0; i < count; i++) scratch[oTailAlpha + i] = tailAlphaScale.Eval(s, i);
                var headCol = headColorScale.Eval(s);
                for (int i = 0; i < count; i++) scratch[oHeadAlpha + i] = headAlphaScale.Eval(s, i);
                if (tst != null) { tst.TailColor = tailCol; tst.HeadColor = headCol; }
            }

            var baseSheet = BaseSheet(ctx);
            bool keepZeroAlpha = UsesOpaqueVertexAlpha;
            const float minAlpha = 1f / 255f;
            var pos = b.TryVectors(Field.Position); var cPos = b.ConstantVectors[(int)Field.Position];
            var prev = b.TryVectors(prevPositionSource); var cPrev = b.ConstantVectors[(int)prevPositionSource];
            var normals = b.TryVectors(Field.Normal); var cNormal = b.ConstantVectors[(int)Field.Normal];
            var colors = b.TryVectors(Field.Color); var cColor = b.ConstantVectors[(int)Field.Color];
            var trail = b.TryFloats(Field.TrailLength); float cTrail = b.ConstantFloats[(int)Field.TrailLength];
            var radii = b.TryFloats(Field.Radius); float cRadius = b.ConstantFloats[(int)Field.Radius];
            var alphas = b.TryFloats(Field.Alpha); float cAlpha = b.ConstantFloats[(int)Field.Alpha];
            var extra1 = b.TryFloats(Field.ShaderExtraData1); float cExtra1 = b.ConstantFloats[(int)Field.ShaderExtraData1];
            var extra2 = b.TryFloats(Field.ShaderExtraData2); float cExtra2 = b.ConstantFloats[(int)Field.ShaderExtraData2];
            var seq = b.TryFloats(Field.SequenceNumber); float cSeq = b.ConstantFloats[(int)Field.SequenceNumber];
            var yaws = flipUvByPitchYaw ? b.TryFloats(Field.Yaw) : null; float cYaw = b.ConstantFloats[(int)Field.Yaw];
            var pitches = flipUvByPitchYaw ? b.TryFloats(Field.Pitch) : null; float cPitch = b.ConstantFloats[(int)Field.Pitch];
            for (int n = 0; n < count; n++)
            {
                int i = sorted ? order[n] : count - 1 - n;
                var position = BiasTowardCamera(pos != null ? pos[i] : cPos, camera.Location);
                var difference = (prev != null ? prev[i] : cPrev) - position;
                float distance = MathF.Max(difference.Length(), 1.1920929e-7f);
                var direction = difference / distance;
                float length = lengthScale * (trail != null ? trail[i] : cTrail) * distance * oneOverDt;
                length *= MathF.Min(1f, s.ParticleAge(i) / MathF.Max(lengthFadeInTime, 1e-9f));
                length = MathF.Max(minLength, MathF.Min(maxLength, length));
                float radius = MathF.Min((radii != null ? radii[i] : cRadius) * radiusScale, constrainRadiusToLengthRatio * length);
                float headRadius = radius * scratch[oHeadTaper + i];
                float tailRadius = radius * scratch[oTailTaper + i];
                if (length <= 0f || (headRadius <= 0f && tailRadius <= 0f)) continue;
                var color = BlendColor(colors != null ? colors[i] : cColor, alphas != null ? alphas[i] : cAlpha, Alpha2(s, i), scales);
                float tailAlpha = Math.Clamp(color.W * scratch[oTailAlpha + i], 0f, 1f);
                float headAlpha = Math.Clamp(color.W * scratch[oHeadAlpha + i], 0f, 1f);
                if (!keepZeroAlpha && tailAlpha < minAlpha && headAlpha < minAlpha) continue;
                var normal = normals != null ? normals[i] : cNormal;
                var planeNormal = orientation switch
                {
                    ParticleOrientation.PARTICLE_ORIENTATION_ALIGN_TO_PARTICLE_NORMAL => normal,
                    ParticleOrientation.PARTICLE_ORIENTATION_WORLD_Z_ALIGNED => Vector3.UnitZ,
                    _ => camera.Location - position,
                };
                var widthAxis = RibbonWidthAxis(direction, planeNormal);
                var facing = orientation == ParticleOrientation.PARTICLE_ORIENTATION_ALIGN_TO_PARTICLE_NORMAL ? normal : direction;
                var center = position + direction * (length * (0.5f - forwardShift));
                var uvScale = new Vector2(CropScale(s, horizontalCropField, i), CropScale(s, verticalCropField, i));
                if (flipUvByPitchYaw)
                {
                    if ((yaws != null ? yaws[i] : cYaw) >= MathF.PI) uvScale.X = -uvScale.X;
                    if ((pitches != null ? pitches[i] : cPitch) >= MathF.PI) uvScale.Y = -uvScale.Y;
                }
                float sequence = SequenceLane(seq != null ? seq[i] : cSeq, false, baseSheet);
                into.Add(new TrailInstance
                {
                    CenterTailAlpha = new Vector4(center, tailAlpha),
                    ColorHead = new Vector4(color.X, color.Y, color.Z, headAlpha),
                    UvCrop = uvScale,
                    AxisU = new Vector4(widthAxis, headRadius),
                    AxisV = new Vector4(direction * (length * 0.5f), tailRadius),
                    SheetInputs = new Vector4(ParticleRandom(s, i), extra1 != null ? extra1[i] : cExtra1, SheetAge(s, i), extra2 != null ? extra2[i] : cExtra2),
                    Sequences = new Vector2(sequence, 0f),
                    FacingAxis = facing,
                });
            }
        }

        protected override bool OverridesFrameZoom => true;

        protected override void DrawUniforms(ParticleSystem s, RenderContext ctx, SpritecardUniforms u)
        {
            s.TryState<TrailState>(this, out var tst);
            SizeClampAndFade(u, enableFadingAndClamping, minSize, startFadeSize.Eval(s), endFadeSize.Eval(s), maxSize);
            ViewAngleFade(u, FadesByViewAngle);
            u.uFrameZoom = Vector2.One;
            u.uTrailHeadColorScale = tst != null ? tst.HeadColor : headColorScale.Eval(s);
            u.uTrailTailColorScale = tst != null ? tst.TailColor : tailColorScale.Eval(s);
        }

        protected override void DrawDynamicUniforms(ParticleSystem s, SpritecardUniforms u, DynamicUniformFlags flags)
        {
            if ((flags & DynamicUniformFlags.SizeBounds) != 0)
                u.uSizeBounds = new Vector4(minSize, startFadeSize.Eval(s), endFadeSize.Eval(s), maxSize);
            if ((flags & DynamicUniformFlags.TrailColors) != 0)
            {
                s.TryState<TrailState>(this, out var tst);
                u.uTrailHeadColorScale = tst != null ? tst.HeadColor : headColorScale.Eval(s);
                u.uTrailTailColorScale = tst != null ? tst.TailColor : tailColorScale.Eval(s);
            }
        }
    }

    /// <summary>C_OP_RenderRopes (VRF RenderRopes): a Catmull-Rom ribbon through the particles, V in world units.</summary>
    public sealed class RenderRopes : SpriteCard
    {
        const int MaxQuads = 65532 / 6, MaxSubdivisions = 128, SegmentBatchSize = 527;
        readonly ParticleOrientation orientation;
        readonly Field orientationField, scalarField, splitField;
        readonly int minTessellation, maxTessellation, textureVParamsCp, scaleCp1, scaleCp2;
        readonly float tessScale, scaleVSizeByDist, scaleVScrollByDist, scaleVOffsetByDist, scalarScale;
        readonly FloatInput vWorldSize, vScrollRate, vOffset, startFadeSize, endFadeSize;
        readonly bool clampV, useScalar, reverse, closedLoop, sortBySegmentId, enableFadingAndClamping, appliesVisibility;
        readonly float minSize, maxSize;
        public readonly bool DrawAsOpaque;
        protected override bool IsOpaque => DrawAsOpaque;

        sealed class State : IReusableState
        {
            public float VOffsetAccumulator, FirstSegmentLength;
            public int FirstParticleId = -1, SegmentOrderCount = -1;
            public Vector2 VMapping = new Vector2(0f, 1f);
            public int[] SegmentOrder;
            public Dictionary<int, int> Repeats, Starts;
            public void Reset()
            {
                VOffsetAccumulator = FirstSegmentLength = 0f;
                FirstParticleId = SegmentOrderCount = -1;
                VMapping = new Vector2(0f, 1f);
                Repeats?.Clear();
                Starts?.Clear();
            }
        }

        internal override void InitState(ParticleSystem s) => s.State<State>(this);

        static void GrowArray<T>(ref T[] arr, int needed)
        {
            if (arr != null && arr.Length >= needed) return;
            int cap = arr == null || arr.Length == 0 ? 64 : arr.Length * 2;
            while (cap < needed) cap *= 2;
            arr = new T[cap];
        }

        static void GrowList<T>(List<T> list, int needed)
        {
            if (list.Capacity >= needed) return;
            int cap = Math.Max(list.Capacity, 256);
            while (cap < needed) cap *= 2;
            list.Capacity = cap;
        }

        public RenderRopes(Kv kv, int behaviorVersion) : base(kv, "materials/particle/base_trail.vtex")
        {
            orientation = (ParticleOrientation)Math.Clamp((int)kv.Enum("m_nOrientationType", ParticleOrientation.PARTICLE_ORIENTATION_SCREEN_ALIGNED), 0, 5);
            orientationField = kv.Field("m_nVectorFieldForOrientation", Field.Normal);
            if (!Fields.IsVector(orientationField)) orientationField = Field.Normal;
            minTessellation = kv.Int("m_nMinTesselation", 1);
            maxTessellation = kv.Int("m_nMaxTesselation", 128);
            tessScale = kv.Float("m_flTessScale", 1f);
            vWorldSize = kv.FloatInput("m_flTextureVWorldSize", 10f);
            vScrollRate = kv.FloatInput("m_flTextureVScrollRate", 0f);
            vOffset = kv.FloatInput("m_flTextureVOffset", 0f);
            textureVParamsCp = kv.Int("m_nTextureVParamsCP", -1);
            clampV = kv.Bool("m_bClampV");
            scaleCp1 = kv.Int("m_nScaleCP1", -1);
            scaleCp2 = kv.Int("m_nScaleCP2", -1);
            scaleVSizeByDist = kv.Float("m_flScaleVSizeByControlPointDistance");
            scaleVScrollByDist = kv.Float("m_flScaleVScrollByControlPointDistance");
            scaleVOffsetByDist = kv.Float("m_flScaleVOffsetByControlPointDistance");
            useScalar = kv.Bool("m_bUseScalarForTextureCoordinate");
            scalarField = kv.Field("m_nScalarFieldForTextureCoordinate", Field.CreationTime);
            scalarScale = kv.Float("m_flScalarAttributeTextureCoordScale", 1f);
            reverse = kv.Bool("m_bReverseOrder");
            closedLoop = kv.Bool("m_bClosedLoop");
            splitField = kv.Field("m_nSplitField", Field.RopeSegmentId);
            sortBySegmentId = kv.Bool("m_bSortBySegmentID");
            DrawAsOpaque = kv.Bool("m_bDrawAsOpaque");
            enableFadingAndClamping = kv.Bool("m_bEnableFadingAndClamping");
            minSize = kv.Float("m_flMinSize");
            maxSize = kv.Float("m_flMaxSize", 2000f);
            startFadeSize = kv.FloatInput("m_flStartFadeSize", 1000f);
            endFadeSize = kv.FloatInput("m_flEndFadeSize", 2000f);
            appliesVisibility = behaviorVersion >= 11;
            if (!startFadeSize.IsLiteral || !endFadeSize.IsLiteral)
                DynamicUniforms |= DynamicUniformFlags.SizeBounds;
            if (textureVParamsCp >= 0 || scaleVSizeByDist != 0f || scaleVOffsetByDist != 0f || !vWorldSize.IsLiteral || !vOffset.IsLiteral)
                DynamicUniforms |= DynamicUniformFlags.RopeVMapping;
            HasStaticUniforms = DynamicUniforms == DynamicUniformFlags.None;
        }

        bool Splits => (int)splitField >= 0 && splitField != Field.NoneDisabled && Fields.IsScalar(splitField);

        struct Node
        {
            public int ParticleIndex, SegmentBits;
            public Vector3 Position, Color, Orientation, Rotation;
            public float Radius, Alpha, Scalar, Extra1, Extra2;
        }

        int WalkIndex(int n, int count) => reverse ? count - 1 - n : n;

        int ResolveIndex(int index, int count)
        {
            if (closedLoop) return index < 0 ? count - 1 : index >= count ? index - count : index;
            return Math.Clamp(index, 0, count - 1);
        }

        /// <summary>VRF RenderRopes.Simulate: updates RopeSegmentData during Step() so operators see fresh segment data.</summary>
        public override void Simulate(ParticleSystem s)
        {
            if (!Splits || s.Particles.Count == 0) return;
            UpdateSegmentData(s, s.State<State>(this), writeBuffer: true);
        }

        /// <summary>
        /// VRF UpdateSegmentData: each particle's place in its segment into RopeSegmentData, and the walk
        /// order grouped by segment.
        /// </summary>
        int[] UpdateSegmentData(ParticleSystem s, State st, bool writeBuffer)
        {
            var b = s.Particles;
            int count = b.Count;
            var segments = b.TryFloats(splitField);
            var data = writeBuffer ? b.Vectors(Field.RopeSegmentData) : null;
            if (segments == null)
            {
                // Single constant segment: skip dictionary grouping completely (covers ropes without RopeSegmentId).
                int last = count - 1;
                float invLast = last > 0 ? 1f / last : 0f;
                if (data != null)
                    for (int i = 0; i < count; i++) data[i] = new Vector3(i, i * invLast, last);
                if (!sortBySegmentId) return null;
                GrowArray(ref st.SegmentOrder, count);
                var ord = st.SegmentOrder;
                for (int i = 0; i < count; i++) ord[reverse ? last - i : i] = i;
                st.SegmentOrderCount = count;
                return ord;
            }
            float cSeg = b.ConstantFloats[(int)splitField];
            var repeats = st.Repeats ?? (st.Repeats = new Dictionary<int, int>());
            var starts = st.Starts ?? (st.Starts = new Dictionary<int, int>());
            repeats.Clear();
            starts.Clear();
            GrowArray(ref st.SegmentOrder, count);
            var order = st.SegmentOrder;
            for (int i = 0; i < count; i++)
            {
                int bits = BitConverter.SingleToInt32Bits(segments != null ? segments[i] : cSeg);
                int place = repeats.TryGetValue(bits, out int r) ? r + 1 : 0;
                repeats[bits] = place;
                if (data != null) data[i] = new Vector3(place, 0f, 0f);
                else order[i] = place;
            }
            int next = 0;
            for (int n = 0; n < count; n++)
            {
                int bits = BitConverter.SingleToInt32Bits(segments != null ? segments[WalkIndex(n, count)] : cSeg);
                if (!starts.ContainsKey(bits)) { starts[bits] = next; next += repeats[bits] + 1; }
            }
            if (data != null)
            {
                for (int i = 0; i < count; i++)
                {
                    int bits = BitConverter.SingleToInt32Bits(segments != null ? segments[i] : cSeg);
                    int last = repeats[bits], place = (int)data[i].X;
                    order[starts[bits] + (reverse ? last - place : place)] = i;
                    data[i] = new Vector3(place, last > 0 ? place / (float)last : 0f, last);
                }
            }
            else
            {
                // Read-only fallback when Fill is called without Step (e.g. unit test).
                var places = PMath.IntScratch(count);
                Array.Copy(order, places, count);
                for (int i = 0; i < count; i++)
                {
                    int bits = BitConverter.SingleToInt32Bits(segments != null ? segments[i] : cSeg);
                    int last = repeats[bits], place = places[i];
                    order[starts[bits] + (reverse ? last - place : place)] = i;
                }
            }
            st.SegmentOrderCount = count;
            return order;
        }

        int TessellationLevel(Node[] nodes, int count, in RenderView camera)
        {
            float minX = float.MaxValue, minY = float.MaxValue, minZ = float.MaxValue;
            float maxX = float.MinValue, maxY = float.MinValue, maxZ = float.MinValue;
            for (int i = 0; i < count; i++)
            {
                var p = nodes[i].Position;
                if (p.X < minX) minX = p.X; if (p.X > maxX) maxX = p.X;
                if (p.Y < minY) minY = p.Y; if (p.Y > maxY) maxY = p.Y;
                if (p.Z < minZ) minZ = p.Z; if (p.Z > maxZ) maxZ = p.Z;
            }
            float dx = maxX - minX, dy = maxY - minY, dz = maxZ - minZ;
            float diagSq = dx * dx + dy * dy + dz * dz;
            float cx = (minX + maxX) * 0.5f - camera.Location.X;
            float cy = (minY + maxY) * 0.5f - camera.Location.Y;
            float cz = (minZ + maxZ) * 0.5f - camera.Location.Z;
            float d2 = cx * cx + cy * cy + cz * cz;
            float coverage = diagSq > d2 ? 1f : Math.Clamp(MathF.Sqrt(diagSq) * camera.ProjectionM22 / MathF.Sqrt(d2), 0f, 1f);
            float metric = MathF.Sqrt(coverage) * 1024f / count;
            int raw = (int)(metric * tessScale * 0.1f);
            int sub = Math.Min(raw, maxTessellation);
            if (minTessellation > sub) sub = minTessellation;
            sub = Math.Clamp(sub, 1, MaxSubdivisions);
            return sub == 1 ? 0 : Log2((uint)(sub - 1)) + 1;
        }

        static int Log2(uint v) { int r = 0; while ((v >>= 1) != 0) r++; return r; }

        (float scroll, float offset, float invSize) TextureV(ParticleSystem s)
        {
            float scroll = vScrollRate.Eval(s), offset = vOffset.Eval(s), size = vWorldSize.Eval(s);
            if (textureVParamsCp >= 0)
            {
                var p = s.ControlPoint(textureVParamsCp).Position;
                return (p.Y, p.Z, 1f / MathF.Max(1.1920929e-7f, p.X));
            }
            if ((scaleVSizeByDist > 0f || scaleVScrollByDist > 0f || scaleVOffsetByDist > 0f) && scaleCp1 > -1 && scaleCp2 > -1)
            {
                float d = Vector3.Distance(s.ControlPoint(scaleCp1).Position, s.ControlPoint(scaleCp2).Position);
                if (scaleVSizeByDist > 0f) size = scaleVSizeByDist * d + size;
                if (scaleVScrollByDist > 0f) scroll = scaleVScrollByDist * d + scroll;
                if (scaleVOffsetByDist > 0f) offset = scaleVOffsetByDist * d + offset;
            }
            return (scroll, offset, 1f / MathF.Max(1.1920929e-7f, size));
        }

        int CollectNodes(ParticleSystem s, RenderContext ctx, State st, Node[] nodes)
        {
            var b = s.Particles;
            int count = b.Count;
            int[] grouped = sortBySegmentId && Splits
                ? (st.SegmentOrderCount == count && st.SegmentOrder != null ? st.SegmentOrder : UpdateSegmentData(s, st, writeBuffer: false))
                : null;
            var scales = EvaluateScales(s, ctx, appliesVisibility);
            float alphaScale = scales.Alpha * scales.VisibleAlpha;
            var colorScale = new Vector4(scales.Color.X, scales.Color.Y, scales.Color.Z, alphaScale);
            if (scales.Radius == 0f || alphaScale == 0f) return 0;
            var pos = b.TryVectors(Field.Position); var cPos = b.ConstantVectors[(int)Field.Position];
            var colors = b.TryVectors(Field.Color); var cColor = b.ConstantVectors[(int)Field.Color];
            var orient = b.TryVectors(orientationField); var cOrient = b.ConstantVectors[(int)orientationField];
            var radii = b.TryFloats(Field.Radius); float cRadius = b.ConstantFloats[(int)Field.Radius];
            var alphas = b.TryFloats(Field.Alpha); float cAlpha = b.ConstantFloats[(int)Field.Alpha];
            var segments = Splits ? b.TryFloats(splitField) : null;
            int cSegBits = Splits ? BitConverter.SingleToInt32Bits(b.ConstantFloats[(int)splitField]) : 0;
            var scalars = useScalar && Fields.IsScalar(scalarField) ? b.TryFloats(scalarField) : null;
            float cScalar = useScalar && Fields.IsScalar(scalarField) ? b.ConstantFloats[(int)scalarField] * scalarScale : 0f;
            var extra1 = b.TryFloats(Field.ShaderExtraData1); float cExtra1 = b.ConstantFloats[(int)Field.ShaderExtraData1];
            var extra2 = b.TryFloats(Field.ShaderExtraData2); float cExtra2 = b.ConstantFloats[(int)Field.ShaderExtraData2];
            var rolls = b.TryFloats(Field.Roll); float cRoll = b.ConstantFloats[(int)Field.Roll];
            var yaws = b.TryFloats(Field.Yaw); float cYaw = b.ConstantFloats[(int)Field.Yaw];
            var pitches = b.TryFloats(Field.Pitch); float cPitch = b.ConstantFloats[(int)Field.Pitch];
            bool hasAlpha2 = Alpha2Field != Field.NoneDisabled && (int)Alpha2Field >= 0 && Fields.IsScalar(Alpha2Field);
            var alpha2Arr = hasAlpha2 ? b.TryFloats(Alpha2Field) : null;
            float cAlpha2 = hasAlpha2 ? b.ConstantFloats[(int)Alpha2Field] : 1f;
            bool simpleMultiply = ColorBlendType == ParticleColorBlendType.PARTICLE_COLOR_BLEND_MULTIPLY;
            float csX = colorScale.X, csY = colorScale.Y, csZ = colorScale.Z, csW = colorScale.W;
            const float inv255 = 1f / 255f;
            for (int n = 0; n < count; n++)
            {
                int i = grouped != null ? grouped[n] : WalkIndex(n, count);
                var pc = colors != null ? colors[i] : cColor;
                float pa = alphas != null ? alphas[i] : cAlpha;
                float a2 = alpha2Arr != null ? alpha2Arr[i] : cAlpha2;
                float rawAlpha = Math.Clamp(alphaScale * 255f * a2 * pa, 0f, 255f);
                float cr, cg, cb, ca;
                if (simpleMultiply)
                {
                    // Preserves byte wrapping and double alpha scale from ColorBlend.ToWrappedBytes + Apply.
                    cr = Math.Clamp((byte)(int)(pc.X * 255f) * csX, 0f, 255f) * inv255;
                    cg = Math.Clamp((byte)(int)(pc.Y * 255f) * csY, 0f, 255f) * inv255;
                    cb = Math.Clamp((byte)(int)(pc.Z * 255f) * csZ, 0f, 255f) * inv255;
                    ca = Math.Clamp(rawAlpha * csW, 0f, 255f) * inv255;
                }
                else
                {
                    var color = ColorBlend.Apply(ColorBlendType, ColorBlend.ToWrappedBytes(pc, rawAlpha), colorScale) * inv255;
                    cr = color.X; cg = color.Y; cb = color.Z; ca = color.W;
                }
                nodes[n] = new Node
                {
                    ParticleIndex = i,
                    SegmentBits = segments != null ? BitConverter.SingleToInt32Bits(segments[i]) : cSegBits,
                    Position = pos != null ? pos[i] : cPos,
                    Radius = (radii != null ? radii[i] : cRadius) * (scales.Radius < 0f ? 1f : scales.Radius),
                    Color = new Vector3(cr, cg, cb),
                    Alpha = ca,
                    Orientation = orient != null ? orient[i] : cOrient,
                    Scalar = scalars != null ? scalars[i] * scalarScale : cScalar,
                    Extra1 = extra1 != null ? extra1[i] : cExtra1,
                    Extra2 = extra2 != null ? extra2[i] : cExtra2,
                    Rotation = new Vector3(rolls != null ? rolls[i] : cRoll, yaws != null ? yaws[i] : cYaw, pitches != null ? pitches[i] : cPitch),
                };
            }
            return count;
        }

        [ThreadStatic] static RopeVertex[] ropeScratch;
        [ThreadStatic] static Node[] ropeNodeScratch;

        public bool TryShareGeometry(RenderRopes source, ParticleSystem s, RenderContext ctx)
        {
            if (source == null || orientation != source.orientation || orientationField != source.orientationField
                || minTessellation != source.minTessellation || maxTessellation != source.maxTessellation || tessScale != source.tessScale
                || useScalar != source.useScalar || (useScalar && (scalarField != source.scalarField || scalarScale != source.scalarScale))
                || reverse != source.reverse || closedLoop != source.closedLoop || splitField != source.splitField || sortBySegmentId != source.sortBySegmentId
                || DrawAsOpaque != source.DrawAsOpaque || UsesOpaqueVertexAlpha != source.UsesOpaqueVertexAlpha
                || ColorBlendType != source.ColorBlendType || Alpha2Field != source.Alpha2Field || appliesVisibility != source.appliesVisibility
                || Layers[0].HasSheet(ctx) != source.Layers[0].HasSheet(ctx))
                return false;
            var aScale = EvaluateScales(s, ctx, appliesVisibility);
            var bScale = source.EvaluateScales(s, ctx, source.appliesVisibility);
            if (aScale.Radius != bScale.Radius || aScale.Alpha != bScale.Alpha || aScale.VisibleAlpha != bScale.VisibleAlpha || aScale.Color != bScale.Color)
                return false;
            if (TextureV(s) != source.TextureV(s)) return false;
            if (s.TryState<State>(this, out var dstSt) && s.TryState<State>(source, out var srcSt))
                dstSt.VMapping = srcSt.VMapping;
            return true;
        }

        /// <summary>VRF RenderRopes.UpdateVertices: four corners per quad.</summary>
        public void Fill(ParticleSystem s, RenderContext ctx, List<RopeVertex> into)
        {
            into.Clear();
            int n = 0;
            FillRaw(s, ctx, ref ropeScratch, ref n);
            if (n == 0) return;
            GrowList(into, n);
            for (int i = 0; i < n; i++) into.Add(ropeScratch[i]);
        }

        public void FillRaw(ParticleSystem s, RenderContext ctx, ref RopeVertex[] items, ref int outCount)
        {
            int count = s.Particles.Count;
            if (count < 2) return;
            if (!s.TryState<State>(this, out var st)) st = s.State<State>(this);
            GrowArray(ref ropeNodeScratch, count);
            var nodes = ropeNodeScratch;
            int nodeCount = CollectNodes(s, ctx, st, nodes);
            if (nodeCount < 2) return;
            var camera = ctx.Camera;
            int segmentCount = closedLoop ? nodeCount : nodeCount - 1;
            int subdivisions = 1 << TessellationLevel(nodes, nodeCount, camera);
            var (scrollRate, vOff, invSize) = TextureV(s);
            int particleId = s.ParticleId(0);
            if (st.FirstParticleId != -1 && particleId != st.FirstParticleId)
                st.VOffsetAccumulator = (st.VOffsetAccumulator + st.FirstSegmentLength) % (1f / invSize);
            st.FirstParticleId = particleId;
            st.VMapping = new Vector2(vOff, invSize);
            bool lengthV = !Layers[0].HasSheet(ctx);
            int maxQuads = Math.Min(MaxQuads, segmentCount * subdivisions);
            int quads = 0;
            float arc = scrollRate * s.Age + st.VOffsetAccumulator;
            float stripX = 0f, stripY = 0f, stripZ = 0f;
            float camX = camera.Location.X, camY = camera.Location.Y, camZ = camera.Location.Z;
            bool normalAligned = orientation == ParticleOrientation.PARTICLE_ORIENTATION_ALIGN_TO_PARTICLE_NORMAL;
            bool worldZAligned = orientation == ParticleOrientation.PARTICLE_ORIENTATION_WORLD_Z_ALIGNED;
            bool skipAlpha = !DrawAsOpaque && !UsesOpaqueVertexAlpha;
            const float minAlpha = 1f / 255f;
            float invSub = 1f / subdivisions;
            float sysAge = s.Age;

            for (int seg = 0; seg < segmentCount && quads < maxQuads; seg++)
            {
                ref readonly var n1 = ref nodes[ResolveIndex(seg, nodeCount)];
                ref readonly var n2 = ref nodes[ResolveIndex(seg + 1, nodeCount)];
                float p1x = n1.Position.X, p1y = n1.Position.Y, p1z = n1.Position.Z;
                float p2x = n2.Position.X, p2y = n2.Position.Y, p2z = n2.Position.Z;
                float sdx = p2x - p1x, sdy = p2y - p1y, sdz = p2z - p1z;
                float segLength = MathF.Sqrt(sdx * sdx + sdy * sdy + sdz * sdz);
                bool endsAtFirst = n2.ParticleIndex == 0 && !closedLoop;
                if (seg < SegmentBatchSize) st.FirstSegmentLength = segLength;
                float vStart = arc, vEnd = endsAtFirst ? 0f : arc + segLength;
                arc += segLength;
                if (n1.SegmentBits != n2.SegmentBits || segLength == 0f) { stripX = stripY = stripZ = 0f; continue; }
                if (skipAlpha && n1.Alpha < minAlpha && n2.Alpha < minAlpha) { stripX = stripY = stripZ = 0f; continue; }
                ref readonly var before = ref nodes[ResolveIndex(seg - 1, nodeCount)];
                ref readonly var after = ref nodes[ResolveIndex(seg + 2, nodeCount)];
                ref readonly var n0 = ref (before.SegmentBits == n1.SegmentBits ? ref before : ref n1);
                ref readonly var n3 = ref (after.SegmentBits == n2.SegmentBits ? ref after : ref n2);
                float r0 = n0.Radius, r1 = n1.Radius, r2 = n2.Radius, r3 = n3.Radius;
                if (r1 <= 0f && r2 <= 0f && r0 <= 0f && r3 <= 0f) { stripX = stripY = stripZ = 0f; continue; }
                if (!lengthV) { vStart = 0f; vEnd = 0f; }
                else if (useScalar) { vStart = n1.Scalar; vEnd = n2.ParticleIndex == 0 ? n1.Scalar : n2.Scalar; }

                int segQuads = Math.Min(subdivisions, maxQuads - quads);
                GrowArray(ref items, outCount + segQuads * 4);

                // Scalar Catmull-Rom polynomial coefficients precomputed once per segment (avoids Mono Vector3 call overhead).
                float p0x = n0.Position.X, p0y = n0.Position.Y, p0z = n0.Position.Z;
                float p3x = n3.Position.X, p3y = n3.Position.Y, p3z = n3.Position.Z;
                float c0x = 2f * p1x, c0y = 2f * p1y, c0z = 2f * p1z;
                float c1x = p2x - p0x, c1y = p2y - p0y, c1z = p2z - p0z;
                float c2x = 2f * p0x - 5f * p1x + 4f * p2x - p3x;
                float c2y = 2f * p0y - 5f * p1y + 4f * p2y - p3y;
                float c2z = 2f * p0z - 5f * p1z + 4f * p2z - p3z;
                float c3x = 3f * p1x - p0x - 3f * p2x + p3x;
                float c3y = 3f * p1y - p0y - 3f * p2y + p3y;
                float c3z = 3f * p1z - p0z - 3f * p2z + p3z;

                float rc0 = 2f * r1, rc1 = r2 - r0, rc2 = 2f * r0 - 5f * r1 + 4f * r2 - r3, rc3 = 3f * r1 - r0 - 3f * r2 + r3;

                float o1x = n1.Orientation.X, o1y = n1.Orientation.Y, o1z = n1.Orientation.Z;
                float dox = n2.Orientation.X - o1x, doy = n2.Orientation.Y - o1y, doz = n2.Orientation.Z - o1z;
                float cl1x = n1.Color.X, cl1y = n1.Color.Y, cl1z = n1.Color.Z, al1 = n1.Alpha;
                float dclx = n2.Color.X - cl1x, dcly = n2.Color.Y - cl1y, dclz = n2.Color.Z - cl1z, dal = n2.Alpha - al1;
                float dv = vEnd - vStart;

                var sheetInputs = new Vector4(0f, n1.Extra1, sysAge, n1.Extra2);
                var segAlphaRadius = new Vector2(al1, r1);
                var segRot = n1.Rotation;

                // Evaluate start sample (t = 0)
                EvalSampleScalar(p1x, p1y, p1z, 0.5f * c1x, 0.5f * c1y, 0.5f * c1z,
                    o1x, o1y, o1z, camX, camY, camZ, normalAligned, worldZAligned,
                    ref stripX, ref stripY, ref stripZ,
                    out float prevWx, out float prevWy, out float prevWz,
                    out float prevFx, out float prevFy, out float prevFz);
                float prevPx = p1x, prevPy = p1y, prevPz = p1z, prevR = r1;
                var prevColor = new Vector4(cl1x, cl1y, cl1z, al1);
                var prevRotRad = new Vector4(segRot.X, segRot.Y, segRot.Z, prevR);
                var prevFacing = new Vector3(prevFx, prevFy, prevFz);
                float t0 = 0f, v0 = vStart;

                for (int step = 1; step <= subdivisions && quads < maxQuads; step++)
                {
                    float t1 = step * invSub;
                    float t1_2 = t1 * t1, t1_3 = t1_2 * t1;
                    float curPx = 0.5f * (c0x + c1x * t1 + c2x * t1_2 + c3x * t1_3);
                    float curPy = 0.5f * (c0y + c1y * t1 + c2y * t1_2 + c3y * t1_3);
                    float curPz = 0.5f * (c0z + c1z * t1 + c2z * t1_2 + c3z * t1_3);
                    float curR = 0.5f * (rc0 + rc1 * t1 + rc2 * t1_2 + rc3 * t1_3);
                    float tanX = 0.5f * (c1x + 2f * c2x * t1 + 3f * c3x * t1_2);
                    float tanY = 0.5f * (c1y + 2f * c2y * t1 + 3f * c3y * t1_2);
                    float tanZ = 0.5f * (c1z + 2f * c2z * t1 + 3f * c3z * t1_2);
                    float ox = o1x + dox * t1, oy = o1y + doy * t1, oz = o1z + doz * t1;
                    EvalSampleScalar(curPx, curPy, curPz, tanX, tanY, tanZ,
                        ox, oy, oz, camX, camY, camZ, normalAligned, worldZAligned,
                        ref stripX, ref stripY, ref stripZ,
                        out float curWx, out float curWy, out float curWz,
                        out float curFx, out float curFy, out float curFz);

                    var curColor = new Vector4(cl1x + dclx * t1, cl1y + dcly * t1, cl1z + dclz * t1, al1 + dal * t1);
                    var curRotRad = new Vector4(segRot.X, segRot.Y, segRot.Z, curR);
                    var curFacing = new Vector3(curFx, curFy, curFz);
                    float v1 = vStart + dv * t1;
                    float startY = 1f - 2f * t0, endY = 1f - 2f * t1;

                    float pRx = prevWx * prevR, pRy = prevWy * prevR, pRz = prevWz * prevR;
                    float cRx = curWx * curR, cRy = curWy * curR, cRz = curWz * curR;

                    int w = outCount;
                    ref var rv0 = ref items[w];
                    rv0.Position = new Vector3(prevPx - pRx, prevPy - pRy, prevPz - pRz);
                    rv0.Color = prevColor; rv0.SheetInputs = sheetInputs; rv0.CornerV = new Vector3(-1f, startY, v0);
                    rv0.RotationRadius = prevRotRad; rv0.WidthAxis = new Vector3(-prevWx, -prevWy, -prevWz); rv0.FacingAxis = prevFacing; rv0.SegmentAlphaRadius = segAlphaRadius;

                    ref var rv1 = ref items[w + 1];
                    rv1.Position = new Vector3(curPx - cRx, curPy - cRy, curPz - cRz);
                    rv1.Color = curColor; rv1.SheetInputs = sheetInputs; rv1.CornerV = new Vector3(-1f, endY, v1);
                    rv1.RotationRadius = curRotRad; rv1.WidthAxis = new Vector3(-curWx, -curWy, -curWz); rv1.FacingAxis = curFacing; rv1.SegmentAlphaRadius = segAlphaRadius;

                    ref var rv2 = ref items[w + 2];
                    rv2.Position = new Vector3(curPx + cRx, curPy + cRy, curPz + cRz);
                    rv2.Color = curColor; rv2.SheetInputs = sheetInputs; rv2.CornerV = new Vector3(1f, endY, v1);
                    rv2.RotationRadius = curRotRad; rv2.WidthAxis = new Vector3(curWx, curWy, curWz); rv2.FacingAxis = curFacing; rv2.SegmentAlphaRadius = segAlphaRadius;

                    ref var rv3 = ref items[w + 3];
                    rv3.Position = new Vector3(prevPx + pRx, prevPy + pRy, prevPz + pRz);
                    rv3.Color = prevColor; rv3.SheetInputs = sheetInputs; rv3.CornerV = new Vector3(1f, startY, v0);
                    rv3.RotationRadius = prevRotRad; rv3.WidthAxis = new Vector3(prevWx, prevWy, prevWz); rv3.FacingAxis = prevFacing; rv3.SegmentAlphaRadius = segAlphaRadius;
                    outCount = w + 4;

                    quads++;
                    prevPx = curPx; prevPy = curPy; prevPz = curPz; prevR = curR;
                    prevWx = curWx; prevWy = curWy; prevWz = curWz;
                    prevColor = curColor; prevRotRad = curRotRad; prevFacing = curFacing;
                    t0 = t1; v0 = v1;
                }
            }
        }

        static void EvalSampleScalar(
            float px, float py, float pz, float tx, float ty, float tz,
            float ox, float oy, float oz, float camX, float camY, float camZ,
            bool normalAligned, bool worldZAligned,
            ref float stripX, ref float stripY, ref float stripZ,
            out float wx, out float wy, out float wz,
            out float fx, out float fy, out float fz)
        {
            float tl2 = tx * tx + ty * ty + tz * tz;
            if (tl2 > 1e-12f) { float inv = 1f / MathF.Sqrt(tl2); tx *= inv; ty *= inv; tz *= inv; }
            else { tx = 1f; ty = 0f; tz = 0f; }

            float pnx, pny, pnz;
            if (normalAligned) { pnx = ox; pny = oy; pnz = oz; fx = ox; fy = oy; fz = oz; }
            else
            {
                fx = tx; fy = ty; fz = tz;
                if (worldZAligned) { pnx = 0f; pny = 0f; pnz = 1f; }
                else { pnx = camX - px; pny = camY - py; pnz = camZ - pz; }
            }

            // RibbonWidthAxis(tangent, planeNormal)
            wx = ty * pnz - tz * pny;
            wy = tz * pnx - tx * pnz;
            wz = tx * pny - ty * pnx;
            float wl2 = wx * wx + wy * wy + wz * wz;
            if (wl2 > 1e-12f)
            {
                float inv = 1f / MathF.Sqrt(wl2);
                wx *= inv; wy *= inv; wz *= inv;
            }
            else
            {
                if (MathF.Abs(tz) < 0.999f) { wx = ty; wy = -tx; wz = 0f; }
                else { wx = 0f; wy = tz; wz = -ty; }
                wl2 = wx * wx + wy * wy + wz * wz;
                if (wl2 > 0f) { float inv = 1f / MathF.Sqrt(wl2); wx *= inv; wy *= inv; wz *= inv; }
                else { wx = 1f; wy = 0f; wz = 0f; }
            }

            if (wx * stripX + wy * stripY + wz * stripZ < 0f) { wx = -wx; wy = -wy; wz = -wz; }
            stripX = wx; stripY = wy; stripZ = wz;
        }

        protected override bool OverridesFrameZoom => true;

        protected override void DrawUniforms(ParticleSystem s, RenderContext ctx, SpritecardUniforms u)
        {
            SizeClampAndFade(u, enableFadingAndClamping, minSize, startFadeSize.Eval(s), endFadeSize.Eval(s), maxSize);
            ViewAngleFade(u, FadesByViewAngle);
            u.uFrameZoom = Vector2.One;
            u.uRopeVMapping = s.TryState<State>(this, out var st) ? st.VMapping : new Vector2(0f, 1f);
            u.uClampV = clampV;
            u.Opaque = DrawAsOpaque;
        }

        protected override void DrawDynamicUniforms(ParticleSystem s, SpritecardUniforms u, DynamicUniformFlags flags)
        {
            if ((flags & DynamicUniformFlags.SizeBounds) != 0)
                u.uSizeBounds = new Vector4(minSize, startFadeSize.Eval(s), endFadeSize.Eval(s), maxSize);
            if ((flags & DynamicUniformFlags.RopeVMapping) != 0)
                u.uRopeVMapping = s.TryState<State>(this, out var st) ? st.VMapping : new Vector2(0f, 1f);
        }
    }
}
