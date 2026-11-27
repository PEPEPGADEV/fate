// Created by ChatGPT/Codex.
using System;
using System.Numerics;

namespace Fbt.Vfx
{
    // VRF ParticlePathParameters / ParticlePath (MIT), used by F-F's rope and flashes.
    readonly struct ParticlePath
    {
        public readonly int Start, Mid, End, BulgeControl;
        readonly float bulge, midPoint;
        readonly Vector3 startOffset, midOffset, endOffset;
        public ParticlePath(Kv kv)
        {
            var p = kv.Sub("m_PathParams");
            Start = Math.Clamp(p.Int("m_nStartControlPointNumber"), 0, ParticleSystem.MaxControlPoints - 1);
            Mid = Math.Clamp(p.Int("m_nMidControlPointNumber", -1), -1, ParticleSystem.MaxControlPoints - 1);
            End = Math.Clamp(p.Int("m_nEndControlPointNumber"), 0, ParticleSystem.MaxControlPoints - 1);
            BulgeControl = p.Int("m_nBulgeControl"); bulge = p.Float("m_flBulge"); midPoint = p.Float("m_flMidPoint", 0.5f);
            startOffset = p.Vec("m_vStartPointOffset"); midOffset = p.Vec("m_vMidPointOffset"); endOffset = p.Vec("m_vEndOffset");
        }
        public (Vector3 start, Vector3 mid, Vector3 end) Points(ParticleSystem s, int from, int to, float time)
        {
            var start = s.ControlPointPositionAt(from, time) + startOffset;
            var end = s.ControlPointPositionAt(to, time) + endOffset;
            if (Mid >= 0) return (start, 2f * s.ControlPointPositionAt(Mid, time) - 0.5f * (start + end) + midOffset, end);
            var mid = Vector3.Lerp(start, end, midPoint);
            if (BulgeControl != 0)
            {
                var forward = s.ControlPoint(BulgeControl == 2 ? to : from).Forward;
                var delta = end - start; float length = delta.Length(), fLength = forward.Length();
                float perpendicularity = length > 0.001f ? 1f - MathF.Abs(Vector3.Dot(delta / length, forward)) : 0f;
                if (fLength > 0.001f) mid += forward * (length * bulge * perpendicularity / fLength);
            }
            else
            {
                int seed = s.Random.Seed;
                mid += new Vector3(s.Random.ForSampleBetween(seed, -bulge, bulge), s.Random.ForSampleBetween(seed + 1, -bulge, bulge), s.Random.ForSampleBetween(seed + 2, -bulge, bulge));
            }
            return (start, mid + midOffset, end);
        }
        public static Vector3 Evaluate((Vector3 start, Vector3 mid, Vector3 end) p, float t) =>
            Vector3.Lerp(Vector3.Lerp(p.start, p.mid, t), Vector3.Lerp(p.mid, p.end, t), t);
    }

    // VRF CreateSequentialPathV2: retain the global path parameter across emission batches.
    sealed class CreateSequentialPathV2 : Initializer
    {
        readonly FloatInput maxDistance, numToAssign;
        readonly bool loop, cpPairs, saveOffset;
        readonly ParticlePath path;
        readonly int spanLength, spanDirection;
        sealed class State { public float Parameter, Step, Count = float.NaN; }
        public CreateSequentialPathV2(Kv kv) : base(kv)
        {
            maxDistance = kv.FloatInput("m_fMaxDistance", 0f); numToAssign = kv.FloatInput("m_flNumToAssign", 100f);
            loop = kv.Bool("m_bLoop", true); cpPairs = kv.Bool("m_bCPPairs"); saveOffset = kv.Bool("m_bSaveOffset");
            path = new ParticlePath(kv); spanDirection = path.End >= path.Start ? 1 : -1;
            spanLength = cpPairs ? Math.Abs(path.End - path.Start) : 1;
            if (spanLength <= 1) cpPairs = false;
        }
        // Created by ChatGPT/Codex.
        public override void Restart(ParticleSystem s) => s.ResetState(this);
        public override ulong WrittenFields => Mask(Field.Position) | Mask(Field.PositionPrevious) | Mask(Field.HitboxOffsetPosition);
        public override void Initialize(ParticleSystem s, int first)
        {
            var state = s.State<State>(this); float count = numToAssign.Eval(s);
            if (count != state.Count)
            {
                state.Count = count; state.Step = count > 1f ? 1f / (count - 1f) : 0f;
                if (cpPairs && spanLength > 1) state.Step *= spanLength;
            }
            var delta = s.ControlPoint(path.Start).Position - s.ControlPoint(path.End).Position;
            bool distinct = !cpPairs || !loop || MathF.Abs(delta.X) > 0.001f || MathF.Abs(delta.Y) > 0.001f || MathF.Abs(delta.Z) > 0.001f;
            var b = s.Particles; var pos = b.Vectors(Field.Position); var prev = b.Vectors(Field.PositionPrevious);
            var offsets = b.Vectors(Field.HitboxOffsetPosition); var times = b.Floats(Field.CreationTime);
            int cachedStart = -1, cachedEnd = -1;
            (Vector3 start, Vector3 mid, Vector3 end) points = default;
            for (int i = first; i < b.Count; i++)
            {
                float t = state.Parameter; int start = path.Start, end = path.End;
                if (cpPairs)
                {
                    start += (int)t * spanDirection; end = start + spanDirection; t -= (int)t;
                    if (spanDirection * (spanDirection + start - path.End) >= 1) { end = path.End; start = end - spanDirection; t = 1f; }
                }
                if (start != cachedStart || end != cachedEnd) { cachedStart = start; cachedEnd = end; points = path.Points(s, start, end, times[i]); }
                var position = ParticlePath.Evaluate(points, t);
                if (saveOffset) offsets[i] = new Vector3(t, start, end);
                float jitter = maxDistance.Eval(s, i);
                position += new Vector3(s.Random.Between(-jitter, jitter), s.Random.Between(-jitter, jitter), s.Random.Between(-jitter, jitter));
                pos[i] = prev[i] = position;
                float previous = state.Parameter; state.Parameter += state.Step;
                if (state.Step > 0.00001f)
                {
                    if (MathF.Abs(state.Parameter - spanLength) < 0.00001f) state.Parameter = spanLength;
                    else if (MathF.Abs(state.Parameter) < 0.00001f) state.Parameter = 0f;
                }
                if (state.Parameter > spanLength || state.Parameter < 0f)
                {
                    float wrapped = state.Step <= 0f ? -state.Parameter : state.Parameter - spanLength;
                    if (loop) state.Parameter = distinct && previous == spanLength ? 0f : wrapped;
                    else { state.Parameter = state.Step >= 0f ? spanLength - wrapped : wrapped; state.Step = -state.Step; }
                }
            }
        }
    }

    // VRF PositionWarp: scale position/previous position in CP-local axes; optional radius and ramp.
    sealed class PositionWarp : Initializer
    {
        // Created by ChatGPT/Codex: VRF resets the authored warp-count ramp for a new burst.
        public override void Restart(ParticleSystem s) => s.ResetState(this);
        readonly VectorInput min, max;
        readonly int cp, radiusComponent;
        public readonly int ScaleControlPoint;
        readonly float warpTime, warpStart, prevScale;
        readonly bool invert, useCount;
        sealed class State { public int Count; }
        public PositionWarp(Kv kv) : base(kv)
        {
            min = kv.VectorInput("m_vecWarpMin", Vector3.One); max = kv.VectorInput("m_vecWarpMax", Vector3.One);
            cp = kv.Int("m_nControlPointNumber"); ScaleControlPoint = kv.Int("m_nScaleControlPointNumber", -1);
            radiusComponent = Math.Clamp(kv.Int("m_nRadiusComponent", -1), -1, 2);
            warpTime = kv.Float("m_flWarpTime"); warpStart = kv.Float("m_flWarpStartTime"); prevScale = kv.Float("m_flPrevPosScale", 1f);
            invert = kv.Bool("m_bInvertWarp"); useCount = kv.Bool("m_bUseCount");
        }
        public override ulong WrittenFields => Mask(Field.Position) | Mask(Field.PositionPrevious) | Mask(Field.Radius);
        public override void Initialize(ParticleSystem s, int first)
        {
            var a = min.Eval(s); var z = max.Eval(s);
            if (invert) (a, z) = (z, a);
            if (ScaleControlPoint >= 0) { var scale = s.ControlPoint(ScaleControlPoint).Position; a *= scale; z *= scale; }
            var state = s.State<State>(this); var b = s.Particles;
            var positions = b.Vectors(Field.Position); var previous = b.Vectors(Field.PositionPrevious);
            var radii = b.Floats(Field.Radius); var times = b.Floats(Field.CreationTime);
            for (int i = first; i < b.Count; i++)
            {
                Vector3 warp;
                if (warpTime == 0f)
                {
                    warp = a + (z - a) * new Vector3(s.Random.NextSeededTwice(), s.Random.NextSeededTwice(), s.Random.NextSeededTwice());
                }
                else
                {
                    float input = useCount ? state.Count++ : times[i], start = warpStart + (useCount ? 0f : s.OperatorTimeBase);
                    warp = Vector3.Lerp(a, z, Functions.RemapClamped(input, start, start + warpTime, 0f, 1f));
                }
                var frame = s.ControlPointTransformAt(cp, times[i]); var origin = frame.Translation;
                var rotation = frame; rotation.Translation = Vector3.Zero;
                var toLocal = Matrix4x4.Transpose(rotation);
                positions[i] = Vector3.Transform(Vector3.TransformNormal(positions[i] - origin, toLocal) * warp, frame);
                previous[i] = Vector3.Transform(Vector3.TransformNormal(previous[i] - origin, toLocal) * warp * prevScale, frame);
                if (radiusComponent >= 0) radii[i] *= radiusComponent == 0 ? warp.X : radiusComponent == 1 ? warp.Y : warp.Z;
            }
        }
    }
}
