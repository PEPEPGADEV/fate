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
        Vector3 headColor = Vector3.One, tailColor = Vector3.One;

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
        }

        static float CropScale(ParticleSystem s, Field f, int i)
        {
            if (!Fields.IsScalar(f)) return 1f;
            float crop = (int)(Math.Clamp(s.Particles.Floats(f)[i] * 0.5f, 0f, 1f) * 255f) / 255f;
            return 1f - crop;
        }

        /// <summary>VRF RenderTrails.UpdateVertices.</summary>
        public void Fill(ParticleSystem s, RenderContext ctx, List<TrailInstance> into)
        {
            into.Clear();
            var camera = ctx.Camera;
            var scales = EvaluateScales(s, ctx, appliesVisibility);
            if (scales.Radius == 0f) return;
            float radiusScale = scales.Radius < 0f ? 1f : scales.Radius;
            float oneOverDt = ignoreDeltaTime || !usesVerletDelta || s.FrameTime == 0f ? 1f : 1f / s.FrameTime;
            var b = s.Particles;
            int count = b.Count;
            bool sorted = SystemSorts && count > 1;
            var order = sorted ? SortBackToFront(s, camera.Location) : null;
            // Inputs evaluate for every particle before the loop, in VRF's order.
            var tailTapers = new float[count]; var headTapers = new float[count];
            var tailAlphas = new float[count]; var headAlphas = new float[count];
            for (int i = 0; i < count; i++) tailTapers[i] = tailRadiusTaper.Eval(s, i);
            for (int i = 0; i < count; i++) headTapers[i] = headRadiusTaper.Eval(s, i);
            tailColor = tailColorScale.Eval(s);
            for (int i = 0; i < count; i++) tailAlphas[i] = tailAlphaScale.Eval(s, i);
            headColor = headColorScale.Eval(s);
            for (int i = 0; i < count; i++) headAlphas[i] = headAlphaScale.Eval(s, i);

            var pos = b.Vectors(Field.Position);
            var prev = b.Vectors(prevPositionSource);
            var normals = b.Vectors(Field.Normal);
            var colors = b.Vectors(Field.Color);
            var trail = b.Floats(Field.TrailLength);
            var radii = b.Floats(Field.Radius);
            var alphas = b.Floats(Field.Alpha);
            var extra1 = b.Floats(Field.ShaderExtraData1);
            var extra2 = b.Floats(Field.ShaderExtraData2);
            var seq = b.Floats(Field.SequenceNumber);
            var yaws = b.Floats(Field.Yaw);
            var pitches = b.Floats(Field.Pitch);
            for (int n = 0; n < count; n++)
            {
                int i = sorted ? order[n] : n;
                var position = BiasTowardCamera(pos[i], camera.Location);
                var difference = prev[i] - position;
                float distance = MathF.Max(difference.Length(), 1.1920929e-7f);
                var direction = difference / distance;
                float length = lengthScale * trail[i] * distance * oneOverDt;
                length *= MathF.Min(1f, s.ParticleAge(i) / MathF.Max(lengthFadeInTime, 1e-9f));
                length = MathF.Max(minLength, MathF.Min(maxLength, length));
                float radius = MathF.Min(radii[i] * radiusScale, constrainRadiusToLengthRatio * length);
                var planeNormal = orientation switch
                {
                    ParticleOrientation.PARTICLE_ORIENTATION_ALIGN_TO_PARTICLE_NORMAL => normals[i],
                    ParticleOrientation.PARTICLE_ORIENTATION_WORLD_Z_ALIGNED => Vector3.UnitZ,
                    _ => camera.Location - position,
                };
                var widthAxis = RibbonWidthAxis(direction, planeNormal);
                var facing = orientation == ParticleOrientation.PARTICLE_ORIENTATION_ALIGN_TO_PARTICLE_NORMAL ? normals[i] : direction;
                var center = position + direction * (length * (0.5f - forwardShift));
                var uvScale = new Vector2(CropScale(s, horizontalCropField, i), CropScale(s, verticalCropField, i));
                if (flipUvByPitchYaw)
                {
                    if (yaws[i] >= MathF.PI) uvScale.X = -uvScale.X;
                    if (pitches[i] >= MathF.PI) uvScale.Y = -uvScale.Y;
                }
                var color = BlendColor(colors[i], alphas[i], Alpha2(s, i), scales);
                float sequence = SequenceLane(seq[i], false, ctx);
                into.Add(new TrailInstance
                {
                    CenterTailAlpha = new Vector4(center, Math.Clamp(color.W * tailAlphas[i], 0f, 1f)),
                    ColorHead = new Vector4(color.X, color.Y, color.Z, Math.Clamp(color.W * headAlphas[i], 0f, 1f)),
                    UvCrop = uvScale,
                    AxisU = new Vector4(widthAxis, radius * headTapers[i]),
                    AxisV = new Vector4(direction * (length * 0.5f), radius * tailTapers[i]),
                    SheetInputs = new Vector4(ParticleRandom(s, i), extra1[i], SheetAge(s, i), extra2[i]),
                    Sequences = new Vector2(sequence, 0f),
                    FacingAxis = facing,
                });
            }
        }

        protected override void DrawUniforms(ParticleSystem s, RenderContext ctx, SpritecardUniforms u)
        {
            SizeClampAndFade(u, enableFadingAndClamping, minSize, startFadeSize.Eval(s), endFadeSize.Eval(s), maxSize);
            ViewAngleFade(u, FadesByViewAngle);
            u.uFrameZoom = Vector2.One;
            u.uTrailHeadColorScale = headColor;
            u.uTrailTailColorScale = tailColor;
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

        sealed class State
        {
            public float VOffsetAccumulator, FirstSegmentLength;
            public int FirstParticleId = -1;
            public Vector2 VMapping = new Vector2(0f, 1f);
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
        }

        bool Splits => (int)splitField >= 0 && splitField != Field.NoneDisabled && Fields.IsScalar(splitField);

        struct Node
        {
            public int ParticleIndex, SegmentBits;
            public Vector3 Position, Color, Orientation, Rotation;
            public float Radius, Alpha, Scalar, Extra1, Extra2;
        }

        struct Sample { public Vector3 Position, WidthAxis, FacingAxis; public float Radius; public Vector4 Color; }

        int WalkIndex(int n, int count) => reverse ? count - 1 - n : n;

        int ResolveIndex(int index, int count)
        {
            if (closedLoop) return index < 0 ? count - 1 : index >= count ? index - count : index;
            return Math.Clamp(index, 0, count - 1);
        }

        /// <summary>
        /// VRF UpdateSegmentData: each particle's place in its segment into RopeSegmentData, and the walk
        /// order grouped by segment.
        /// </summary>
        // shortcut: rebuilt every draw; VRF rebuilds on spawn and kill events, which differs only when the split field changes on its own.
        int[] SegmentOrder(ParticleSystem s)
        {
            var b = s.Particles;
            int count = b.Count;
            var segments = b.Floats(splitField);
            var data = b.Vectors(Field.RopeSegmentData);
            var repeats = new Dictionary<int, int>();
            var starts = new Dictionary<int, int>();
            for (int i = 0; i < count; i++)
            {
                int bits = BitConverter.SingleToInt32Bits(segments[i]);
                int place = repeats.TryGetValue(bits, out int r) ? r + 1 : 0;
                repeats[bits] = place;
                data[i] = new Vector3(place, 0f, 0f);
            }
            int next = 0;
            for (int n = 0; n < count; n++)
            {
                int bits = BitConverter.SingleToInt32Bits(segments[WalkIndex(n, count)]);
                if (!starts.ContainsKey(bits)) { starts[bits] = next; next += repeats[bits] + 1; }
            }
            var order = new int[count];
            for (int i = 0; i < count; i++)
            {
                int bits = BitConverter.SingleToInt32Bits(segments[i]);
                int last = repeats[bits], place = (int)data[i].X;
                order[starts[bits] + (reverse ? last - place : place)] = i;
                data[i] = new Vector3(place, last > 0 ? place / (float)last : 0f, last);
            }
            return order;
        }

        int TessellationLevel(Node[] nodes, int count, in RenderView camera)
        {
            var min = new Vector3(float.MaxValue);
            var max = new Vector3(float.MinValue);
            for (int i = 0; i < count; i++) { min = Vector3.Min(min, nodes[i].Position); max = Vector3.Max(max, nodes[i].Position); }
            float diagonal = Vector3.Distance(max, min);
            var center = (min + max) * 0.5f;
            float d2 = Vector3.DistanceSquared(center, camera.Location);
            float coverage = diagonal * diagonal > d2 ? 1f : Math.Clamp(diagonal * camera.ProjectionM22 / MathF.Sqrt(d2), 0f, 1f);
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

        int CollectNodes(ParticleSystem s, RenderContext ctx, Node[] nodes)
        {
            var b = s.Particles;
            int count = b.Count;
            int[] grouped = sortBySegmentId && Splits ? SegmentOrder(s) : null;
            var scales = EvaluateScales(s, ctx, appliesVisibility);
            float alphaScale = scales.Alpha * scales.VisibleAlpha;
            var colorScale = new Vector4(scales.Color.X, scales.Color.Y, scales.Color.Z, alphaScale);
            if (scales.Radius == 0f || alphaScale == 0f) return 0;
            var pos = b.Vectors(Field.Position);
            var colors = b.Vectors(Field.Color);
            var orient = b.Vectors(orientationField);
            var radii = b.Floats(Field.Radius);
            var alphas = b.Floats(Field.Alpha);
            var segments = Splits ? b.Floats(splitField) : null;
            var scalars = useScalar && Fields.IsScalar(scalarField) ? b.Floats(scalarField) : null;
            var extra1 = b.Floats(Field.ShaderExtraData1);
            var extra2 = b.Floats(Field.ShaderExtraData2);
            var rolls = b.Floats(Field.Roll);
            var yaws = b.Floats(Field.Yaw);
            var pitches = b.Floats(Field.Pitch);
            for (int n = 0; n < count; n++)
            {
                int i = grouped != null ? grouped[n] : WalkIndex(n, count);
                // The tint wraps past 1, and the alpha scale applies twice (with the alpha and with the colour scale), as in VRF.
                var color = ColorBlend.Apply(ColorBlendType,
                    ColorBlend.ToWrappedBytes(colors[i], Math.Clamp(alphaScale * 255f * Alpha2(s, i) * alphas[i], 0f, 255f)), colorScale) / 255f;
                nodes[n] = new Node
                {
                    ParticleIndex = i,
                    SegmentBits = segments != null ? BitConverter.SingleToInt32Bits(segments[i]) : 0,
                    Position = pos[i],
                    Radius = radii[i] * scales.Radius,
                    Color = new Vector3(color.X, color.Y, color.Z),
                    Alpha = color.W,
                    Orientation = orient[i],
                    Scalar = scalars != null ? scalars[i] * scalarScale : 0f,
                    Extra1 = extra1[i],
                    Extra2 = extra2[i],
                    Rotation = new Vector3(rolls[i], yaws[i], pitches[i]),
                };
            }
            return count;
        }

        /// <summary>VRF RenderRopes.UpdateVertices: four corners per quad.</summary>
        public void Fill(ParticleSystem s, RenderContext ctx, List<RopeVertex> into)
        {
            into.Clear();
            var st = s.State<State>(this);
            var nodes = new Node[s.Particles.Count];
            int nodeCount = CollectNodes(s, ctx, nodes);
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
            var stripAxis = Vector3.Zero;
            for (int seg = 0; seg < segmentCount && quads < maxQuads; seg++)
            {
                var n1 = nodes[ResolveIndex(seg, nodeCount)];
                var n2 = nodes[ResolveIndex(seg + 1, nodeCount)];
                float segLength = Vector3.Distance(n1.Position, n2.Position);
                bool endsAtFirst = n2.ParticleIndex == 0 && !closedLoop;
                if (seg < SegmentBatchSize) st.FirstSegmentLength = segLength;
                float vStart = arc, vEnd = endsAtFirst ? 0f : arc + segLength;
                arc += segLength;
                if (n1.SegmentBits != n2.SegmentBits || segLength == 0f) { stripAxis = Vector3.Zero; continue; }
                var before = nodes[ResolveIndex(seg - 1, nodeCount)];
                var after = nodes[ResolveIndex(seg + 2, nodeCount)];
                var n0 = before.SegmentBits == n1.SegmentBits ? before : n1;
                var n3 = after.SegmentBits == n2.SegmentBits ? after : n2;
                if (!lengthV) { vStart = 0f; vEnd = 0f; }
                else if (useScalar) { vStart = n1.Scalar; vEnd = n2.ParticleIndex == 0 ? n1.Scalar : n2.Scalar; }

                var previous = Evaluate(n0, n1, n2, n3, 0f, camera);
                Align(ref previous, ref stripAxis);
                for (int step = 1; step <= subdivisions && quads < maxQuads; step++)
                {
                    float t0 = (step - 1) / (float)subdivisions, t1 = step / (float)subdivisions;
                    var current = Evaluate(n0, n1, n2, n3, t1, camera);
                    Align(ref current, ref stripAxis);
                    WriteQuad(into, n1, previous, current, t0, t1, Functions.Lerp(vStart, vEnd, t0), Functions.Lerp(vStart, vEnd, t1), s.Age);
                    quads++;
                    previous = current;
                }
            }
        }

        Sample Evaluate(in Node n0, in Node n1, in Node n2, in Node n3, float t, in RenderView camera)
        {
            var position = CatmullRom(n0.Position, n1.Position, n2.Position, n3.Position, t);
            float radius = CatmullRom(n0.Radius, n1.Radius, n2.Radius, n3.Radius, t);
            var tangent = SafeNormalize(CatmullRomTangent(n0.Position, n1.Position, n2.Position, n3.Position, t), Vector3.UnitX, 1e-12f);
            bool normalAligned = orientation == ParticleOrientation.PARTICLE_ORIENTATION_ALIGN_TO_PARTICLE_NORMAL;
            var o = Vector3.Lerp(n1.Orientation, n2.Orientation, t);
            var planeNormal = orientation switch
            {
                ParticleOrientation.PARTICLE_ORIENTATION_ALIGN_TO_PARTICLE_NORMAL => o,
                ParticleOrientation.PARTICLE_ORIENTATION_WORLD_Z_ALIGNED => Vector3.UnitZ,
                _ => camera.Location - position,
            };
            return new Sample
            {
                Position = position,
                WidthAxis = RibbonWidthAxis(tangent, planeNormal),
                FacingAxis = normalAligned ? o : tangent,
                Radius = radius,
                Color = new Vector4(Vector3.Lerp(n1.Color, n2.Color, t), Functions.Lerp(n1.Alpha, n2.Alpha, t)),
            };
        }

        static void Align(ref Sample sample, ref Vector3 stripAxis)
        {
            if (Vector3.Dot(sample.WidthAxis, stripAxis) < 0f) sample.WidthAxis = -sample.WidthAxis;
            stripAxis = sample.WidthAxis;
        }

        static void WriteQuad(List<RopeVertex> into, in Node segmentStart, in Sample start, in Sample end, float startT, float endT, float vStart, float vEnd, float sheetAge)
        {
            float startY = 1f - 2f * startT, endY = 1f - 2f * endT;
            // A rope hands over no random value, and the system's age in place of the particle's.
            var sheetInputs = new Vector4(0f, segmentStart.Extra1, sheetAge, segmentStart.Extra2);
            into.Add(Corner(start, -1f, startY, vStart, segmentStart, sheetInputs));
            into.Add(Corner(end, -1f, endY, vEnd, segmentStart, sheetInputs));
            into.Add(Corner(end, 1f, endY, vEnd, segmentStart, sheetInputs));
            into.Add(Corner(start, 1f, startY, vStart, segmentStart, sheetInputs));
        }

        static RopeVertex Corner(in Sample sample, float side, float cornerY, float v, in Node segmentStart, Vector4 sheetInputs)
        {
            var w = sample.WidthAxis * side;
            return new RopeVertex
            {
                Position = sample.Position + w * sample.Radius,
                Color = sample.Color,
                SheetInputs = sheetInputs,
                CornerV = new Vector3(side, cornerY, v),
                RotationRadius = new Vector4(segmentStart.Rotation, sample.Radius),
                WidthAxis = w,
                FacingAxis = sample.FacingAxis,
                SegmentAlphaRadius = new Vector2(segmentStart.Alpha, segmentStart.Radius),
            };
        }

        protected override void DrawUniforms(ParticleSystem s, RenderContext ctx, SpritecardUniforms u)
        {
            SizeClampAndFade(u, enableFadingAndClamping, minSize, startFadeSize.Eval(s), endFadeSize.Eval(s), maxSize);
            ViewAngleFade(u, FadesByViewAngle);
            u.uFrameZoom = Vector2.One;
            u.uRopeVMapping = s.State<State>(this).VMapping;
            u.uClampV = clampV;
            u.Opaque = DrawAsOpaque;
        }

        internal static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return 0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (3f * p1 - p0 - 3f * p2 + p3) * t3);
        }

        static float CatmullRom(float p0, float p1, float p2, float p3, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return 0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (3f * p1 - p0 - 3f * p2 + p3) * t3);
        }

        static Vector3 CatmullRomTangent(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t) =>
            0.5f * ((p2 - p0) + 2f * (2f * p0 - 5f * p1 + 4f * p2 - p3) * t + 3f * (3f * p1 - p0 - 3f * p2 + p3) * t * t);
    }
}
