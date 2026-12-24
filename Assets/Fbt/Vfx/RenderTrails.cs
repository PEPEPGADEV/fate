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

    /// <summary>C_OP_RenderTrails (VRF RenderTrails): each particle stretched back along its motion.</summary>
    public sealed class RenderTrails : SpriteCard
    {
        readonly bool enableFadingAndClamping, usesVerletDelta, flipUvByPitchYaw, ignoreDeltaTime, appliesVisibility;
        readonly float minSize, maxSize, maxLength, minLength, lengthScale, lengthFadeInTime, constrainRadiusToLengthRatio, forwardShift;
        readonly FloatInput startFadeSize, endFadeSize, headRadiusTaper, tailRadiusTaper, headAlphaScale, tailAlphaScale;
        readonly VectorInput headColorScale, tailColorScale;
        readonly bool allTrailInputsLiteral, tailColorLiteral, headColorLiteral;
        readonly float litTailR, litHeadR, litTailA, litHeadA;
        readonly Vector3 litTailColor, litHeadColor;
        readonly ParticleOrientation orientation;
        readonly Field prevPositionSource, horizontalCropField, verticalCropField;

        sealed class TrailState : IReusableState
        {
            public Vector3 HeadColor = Vector3.One, TailColor = Vector3.One;
            public float[] Inputs;
            public int CachedCount = -1, LastEvalGen = -1;
            public float LastEvalAge = float.NaN;
            public void Reset()
            {
                HeadColor = TailColor = Vector3.One;
                CachedCount = LastEvalGen = -1;
                LastEvalAge = float.NaN;
            }
        }

        public RenderTrails(Kv kv, int behaviorVersion) : base(kv, "materials/particle/base_trail.vtex")
        {
            AllocateStateSlot();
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
            if (!kv.Has("m_vecTailColorScale") && !kv.Has("m_flTailAlphaScale") && kv.Has("m_vEndTrailTintFactor"))
            {
                var tint = kv.List("m_vEndTrailTintFactor");
                if (tint.Count >= 3)
                {
                    float r = Convert.ToSingle(tint[0]), g = Convert.ToSingle(tint[1]), b = Convert.ToSingle(tint[2]);
                    tailColorScale = VectorInput.Literal(new Vector3(r, g, b));
                    if (tint.Count >= 4) tailAlphaScale = FloatInput.Literal(Convert.ToSingle(tint[3]));
                }
            }
            allTrailInputsLiteral = headRadiusTaper.IsLiteral && tailRadiusTaper.IsLiteral
                && headAlphaScale.IsLiteral && tailAlphaScale.IsLiteral;
            if (allTrailInputsLiteral)
            {
                litTailR = tailRadiusTaper.Eval(null);
                litHeadR = headRadiusTaper.Eval(null);
                litTailA = tailAlphaScale.Eval(null);
                litHeadA = headAlphaScale.Eval(null);
            }
            tailColorLiteral = tailColorScale.IsLiteral;
            headColorLiteral = headColorScale.IsLiteral;
            if (tailColorLiteral) litTailColor = tailColorScale.Eval(null);
            if (headColorLiteral) litHeadColor = headColorScale.Eval(null);
            appliesVisibility = behaviorVersion >= 11;
            if (enableFadingAndClamping && (!startFadeSize.IsLiteral || !endFadeSize.IsLiteral)) DynamicUniforms |= DynamicUniformFlags.SizeBounds;
            if (!headColorLiteral || !tailColorLiteral) DynamicUniforms |= DynamicUniformFlags.TrailColors;
            HasStaticUniforms = DynamicUniforms == DynamicUniformFlags.None;
        }

        static float CropScaleValue(float v) => 1f - (int)(Math.Clamp(v * 0.5f, 0f, 1f) * 255f) / 255f;

        internal override void InitState(ParticleSystem s) => EvaluateTrailInputs(s, s.State<TrailState>(this), allowSkip: true);
        public override void Restart(ParticleSystem s) => EvaluateTrailInputs(s, s.State<TrailState>(this), allowSkip: false);
        public override void InitializeParticles(ParticleSystem s, int first) => EvaluateTrailInputs(s, s.State<TrailState>(this), allowSkip: true);
        public override void Simulate(ParticleSystem s) =>
            EvaluateTrailInputs(s, s.State<TrailState>(this), allowSkip: allTrailInputsLiteral && tailColorLiteral && headColorLiteral);

        void EvaluateTrailInputs(ParticleSystem s, TrailState tst, bool allowSkip)
        {
            int count = s.Particles.Count;
            if (allowSkip && tst.CachedCount == count && tst.LastEvalAge == s.Age && tst.LastEvalGen == s.RestartGeneration) return;
            tst.CachedCount = count;
            tst.LastEvalAge = s.Age;
            tst.LastEvalGen = s.RestartGeneration;
            if (allTrailInputsLiteral)
            {
                tst.TailColor = tailColorLiteral ? litTailColor : tailColorScale.Eval(s);
                tst.HeadColor = headColorLiteral ? litHeadColor : headColorScale.Eval(s);
                return;
            }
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
                tst.TailColor = tailColorLiteral ? litTailColor : tailColorScale.Eval(s);
                for (int i = 0; i < count; i++) buf[count * 2 + i] = tailAlphaScale.Eval(s, i);
                tst.HeadColor = headColorLiteral ? litHeadColor : headColorScale.Eval(s);
                for (int i = 0; i < count; i++) buf[count * 3 + i] = headAlphaScale.Eval(s, i);
            }
            else
            {
                tst.TailColor = tailColorLiteral ? litTailColor : tailColorScale.Eval(s);
                tst.HeadColor = headColorLiteral ? litHeadColor : headColorScale.Eval(s);
            }
        }

        public float MaxLength => maxLength;

        [ThreadStatic] static TrailInstance[] trailScratch;

        /// <summary>VRF RenderTrails.UpdateVertices.</summary>
        public void Fill(ParticleSystem s, RenderContext ctx, List<TrailInstance> into) { into.Clear(); FillAppend(s, ctx, into); }

        public void FillAppend(ParticleSystem s, RenderContext ctx, List<TrailInstance> into)
        {
            int n = 0;
            FillRaw(s, ctx, ref trailScratch, ref n);
            if (n == 0) return;
            int needed = into.Count + n;
            if (into.Capacity < needed)
            {
                int cap = Math.Max(into.Capacity, 64);
                while (cap < needed) cap *= 2;
                into.Capacity = cap;
            }
            for (int i = 0; i < n; i++) into.Add(trailScratch[i]);
        }

        public void FillRaw(ParticleSystem s, RenderContext ctx, ref TrailInstance[] items, ref int outCount)
        {
            var camera = ctx.Camera;
            var scales = EvaluateScales(s, ctx, appliesVisibility);
            if (scales.Radius == 0f) return;
            float radiusScale = scales.Radius < 0f ? 1f : scales.Radius;
            float oneOverDt = ignoreDeltaTime || !usesVerletDelta || s.FrameTime == 0f ? 1f : 1f / s.FrameTime;
            var b = s.Particles;
            int count = b.Count;
            if (count == 0) return;
            PMath.GrowArrayPreserve(ref items, outCount + count);
            bool sorted = SortsByDistance && count > 1;
            var order = sorted ? SortBackToFront(s, camera.Location) : null;
            int oTailTaper = 0, oHeadTaper = count, oTailAlpha = count * 2, oHeadAlpha = count * 3;
            s.TryState<TrailState>(this, out var tst);
            float[] scratch = null;
            if (!allTrailInputsLiteral)
            {
                if (tst != null && tst.CachedCount == count && tst.Inputs != null) scratch = tst.Inputs;
                else
                {
                    // Single-thread fallback when Fill is called without Step/InitializeParticles (e.g. direct unit test).
                    scratch = PMath.FloatScratch(count * 4);
                    for (int i = 0; i < count; i++) scratch[oTailTaper + i] = tailRadiusTaper.Eval(s, i);
                    for (int i = 0; i < count; i++) scratch[oHeadTaper + i] = headRadiusTaper.Eval(s, i);
                    var tailCol = tailColorLiteral ? litTailColor : tailColorScale.Eval(s);
                    for (int i = 0; i < count; i++) scratch[oTailAlpha + i] = tailAlphaScale.Eval(s, i);
                    var headCol = headColorLiteral ? litHeadColor : headColorScale.Eval(s);
                    for (int i = 0; i < count; i++) scratch[oHeadAlpha + i] = headAlphaScale.Eval(s, i);
                    if (tst != null) { tst.TailColor = tailCol; tst.HeadColor = headCol; }
                }
            }
            else if (tst != null && (!tailColorLiteral || !headColorLiteral) && tst.CachedCount != count)
            {
                tst.TailColor = tailColorLiteral ? litTailColor : tailColorScale.Eval(s);
                tst.HeadColor = headColorLiteral ? litHeadColor : headColorScale.Eval(s);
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
            float constSeq = seq == null ? SequenceLane(cSeq, false, baseSheet) : 0f;
            var yaws = flipUvByPitchYaw ? b.TryFloats(Field.Yaw) : null; float cYaw = b.ConstantFloats[(int)Field.Yaw];
            var pitches = flipUvByPitchYaw ? b.TryFloats(Field.Pitch) : null; float cPitch = b.ConstantFloats[(int)Field.Pitch];
            var created = b.TryFloats(Field.CreationTime); float cCreated = b.ConstantFloats[(int)Field.CreationTime];
            var life = AgeAnimationType == ParticleAnimationType.ANIMATION_TYPE_FIT_LIFETIME ? b.TryFloats(Field.LifeDuration) : null;
            float cLife = b.ConstantFloats[(int)Field.LifeDuration];
            var manualFrame = AgeAnimationType == ParticleAnimationType.ANIMATION_TYPE_MANUAL_FRAMES ? b.TryFloats(Field.ManualAnimationFrame) : null;
            float cManual = b.ConstantFloats[(int)Field.ManualAnimationFrame];
            bool needsRandom = NeedsParticleRandom;
            var ids = needsRandom ? b.TryFloats(Field.ParticleId) : null; float cId = b.ConstantFloats[(int)Field.ParticleId];
            bool hasAlpha2 = Alpha2Field != Field.NoneDisabled && (int)Alpha2Field >= 0 && Fields.IsScalar(Alpha2Field);
            var alpha2Arr = hasAlpha2 ? b.TryFloats(Alpha2Field) : null;
            float cAlpha2 = hasAlpha2 ? b.ConstantFloats[(int)Alpha2Field] : 1f;
            bool hasHCrop = Fields.IsScalar(horizontalCropField);
            var hCrop = hasHCrop ? b.TryFloats(horizontalCropField) : null;
            float cHCrop = hasHCrop && hCrop == null ? CropScaleValue(b.ConstantFloats[(int)horizontalCropField]) : 1f;
            bool hasVCrop = Fields.IsScalar(verticalCropField);
            var vCrop = hasVCrop ? b.TryFloats(verticalCropField) : null;
            float cVCrop = hasVCrop && vCrop == null ? CropScaleValue(b.ConstantFloats[(int)verticalCropField]) : 1f;
            float sysAge = s.Age;
            float oneOverFadeIn = 1f / MathF.Max(lengthFadeInTime, 1e-9f);
            var camLoc = camera.Location;
            bool alignNormal = orientation == ParticleOrientation.PARTICLE_ORIENTATION_ALIGN_TO_PARTICLE_NORMAL;
            bool worldZ = orientation == ParticleOrientation.PARTICLE_ORIENTATION_WORLD_Z_ALIGNED;

            for (int n = 0; n < count; n++)
            {
                int i = sorted ? order[n] : count - 1 - n;
                var color = BlendColor(colors != null ? colors[i] : cColor, alphas != null ? alphas[i] : cAlpha, alpha2Arr != null ? alpha2Arr[i] : cAlpha2, scales);
                float tailAlpha = Math.Clamp(color.W * (allTrailInputsLiteral ? litTailA : scratch[oTailAlpha + i]), 0f, 1f);
                float headAlpha = Math.Clamp(color.W * (allTrailInputsLiteral ? litHeadA : scratch[oHeadAlpha + i]), 0f, 1f);
                if (!keepZeroAlpha && tailAlpha < minAlpha && headAlpha < minAlpha) continue;
                var position = BiasTowardCamera(pos != null ? pos[i] : cPos, camLoc);
                var difference = (prev != null ? prev[i] : cPrev) - position;
                float distance = MathF.Max(difference.Length(), 1.1920929e-7f);
                var direction = difference / distance;
                float pAge = sysAge - (created != null ? created[i] : cCreated);
                float length = lengthScale * (trail != null ? trail[i] : cTrail) * distance * oneOverDt;
                length *= MathF.Min(1f, pAge * oneOverFadeIn);
                length = MathF.Max(minLength, MathF.Min(maxLength, length));
                float radius = MathF.Min((radii != null ? radii[i] : cRadius) * radiusScale, constrainRadiusToLengthRatio * length);
                float headRadius = radius * (allTrailInputsLiteral ? litHeadR : scratch[oHeadTaper + i]);
                float tailRadius = radius * (allTrailInputsLiteral ? litTailR : scratch[oTailTaper + i]);
                if (length <= 0f || (headRadius <= 0f && tailRadius <= 0f)) continue;
                var normal = normals != null ? normals[i] : cNormal;
                var planeNormal = alignNormal ? normal : worldZ ? Vector3.UnitZ : camLoc - position;
                var widthAxis = RibbonWidthAxis(direction, planeNormal);
                var facing = alignNormal ? normal : direction;
                var center = position + direction * (length * (0.5f - forwardShift));
                var uvScale = new Vector2(hCrop != null ? CropScaleValue(hCrop[i]) : cHCrop, vCrop != null ? CropScaleValue(vCrop[i]) : cVCrop);
                if (flipUvByPitchYaw)
                {
                    if ((yaws != null ? yaws[i] : cYaw) >= MathF.PI) uvScale.X = -uvScale.X;
                    if ((pitches != null ? pitches[i] : cPitch) >= MathF.PI) uvScale.Y = -uvScale.Y;
                }
                float sequence = seq == null ? constSeq : SequenceLane(seq[i], false, baseSheet);
                float sheetAge;
                if (AgeAnimationType == ParticleAnimationType.ANIMATION_TYPE_FIT_LIFETIME)
                {
                    float l = life != null ? life[i] : cLife;
                    sheetAge = l > 0f ? pAge / l : 0f;
                }
                else if (AgeAnimationType == ParticleAnimationType.ANIMATION_TYPE_MANUAL_FRAMES)
                    sheetAge = manualFrame != null ? manualFrame[i] : cManual;
                else sheetAge = pAge;
                float pRand = needsRandom ? s.Random.ForParticle((int)(ids != null ? ids[i] : cId), 235) : 0f;

                ref var dst = ref items[outCount++];
                dst.CenterTailAlpha = new Vector4(center, tailAlpha);
                dst.ColorHead = new Vector4(color.X, color.Y, color.Z, headAlpha);
                dst.UvCrop = uvScale;
                dst.AxisU = new Vector4(widthAxis, headRadius);
                dst.AxisV = new Vector4(direction * (length * 0.5f), tailRadius);
                dst.SheetInputs = new Vector4(pRand, extra1 != null ? extra1[i] : cExtra1, sheetAge, extra2 != null ? extra2[i] : cExtra2);
                dst.Sequences = new Vector2(sequence, 0f);
                dst.FacingAxis = facing;
            }
        }

        protected override bool OverridesFrameZoom => true;

        protected override void DrawUniforms(ParticleSystem s, RenderContext ctx, SpritecardUniforms u)
        {
            s.TryState<TrailState>(this, out var tst);
            SizeClampAndFade(u, enableFadingAndClamping, minSize, startFadeSize.Eval(s), endFadeSize.Eval(s), maxSize);
            ViewAngleFade(u, FadesByViewAngle);
            u.uFrameZoom = Vector2.One;
            u.uTrailHeadColorScale = headColorLiteral ? litHeadColor : tst != null ? tst.HeadColor : headColorScale.Eval(s);
            u.uTrailTailColorScale = tailColorLiteral ? litTailColor : tst != null ? tst.TailColor : tailColorScale.Eval(s);
        }

        protected override void DrawDynamicUniforms(ParticleSystem s, SpritecardUniforms u, DynamicUniformFlags flags)
        {
            if ((flags & DynamicUniformFlags.SizeBounds) != 0)
                u.uSizeBounds = new Vector4(minSize, startFadeSize.Eval(s), endFadeSize.Eval(s), maxSize);
            if ((flags & DynamicUniformFlags.TrailColors) != 0)
            {
                s.TryState<TrailState>(this, out var tst);
                u.uTrailHeadColorScale = headColorLiteral ? litHeadColor : tst != null ? tst.HeadColor : headColorScale.Eval(s);
                u.uTrailTailColorScale = tailColorLiteral ? litTailColor : tst != null ? tst.TailColor : tailColorScale.Eval(s);
            }
        }
    }
}
