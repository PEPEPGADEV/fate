using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Fbt.Vfx
{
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
            BulgeControl = p.Int("m_nBulgeControl");
            bulge = p.Float("m_flBulge");
            midPoint = p.Float("m_flMidPoint", 0.5f);
            startOffset = p.Vec("m_vStartPointOffset");
            midOffset = p.Vec("m_vMidPointOffset");
            endOffset = p.Vec("m_vEndOffset");
        }

        public (Vector3 start, Vector3 mid, Vector3 end) Points(ParticleSystem s, int from, int to, float time)
        {
            var start = s.ControlPointPositionAt(from, time) + startOffset;
            var end = s.ControlPointPositionAt(to, time) + endOffset;
            if (Mid >= 0) return (start, 2f * s.ControlPointPositionAt(Mid, time) - 0.5f * (start + end) + midOffset, end);
            var mid = Vector3.Lerp(start, end, midPoint);
            if (BulgeControl != 0)
            {
                var forward = s.ControlPointRef(BulgeControl == 2 ? to : from).Forward;
                var delta = end - start;
                float length = delta.Length(), fLength = forward.Length();
                float perpendicularity = length > 0.001f ? 1f - MathF.Abs(Vector3.Dot(delta / length, forward)) : 0f;
                if (fLength > 0.001f) mid += forward * (length * bulge * perpendicularity / fLength);
            }
            else
            {
                int seed = s.Random.Seed;
                mid += new Vector3(
                    s.Random.ForSampleBetween(seed, -bulge, bulge),
                    s.Random.ForSampleBetween(seed + 1, -bulge, bulge),
                    s.Random.ForSampleBetween(seed + 2, -bulge, bulge));
            }
            return (start, mid + midOffset, end);
        }

        public static Vector3 Evaluate((Vector3 start, Vector3 mid, Vector3 end) p, float t) =>
            Vector3.Lerp(Vector3.Lerp(p.start, p.mid, t), Vector3.Lerp(p.mid, p.end, t), t);
    }

    sealed class CreateSequentialPath : Initializer
    {
        readonly float jitter, count;
        readonly bool loop, pairs, save;
        readonly ParticlePath path;
        sealed class State : IReusableState
        {
            public bool Ready;
            public float T, CP, Step, CPStep, Wrap = -1f;
            public void Reset() { Ready = false; T = CP = Step = CPStep = 0f; Wrap = -1f; }
        }

        public CreateSequentialPath(Kv kv) : base(kv)
        {
            AllocateStateSlot();
            jitter = kv.Float("m_fMaxDistance");
            count = kv.Float("m_flNumToAssign", 100f);
            loop = kv.Bool("m_bLoop", true);
            pairs = kv.Bool("m_bCPPairs");
            save = kv.Bool("m_bSaveOffset");
            path = new ParticlePath(kv);
        }

        public override void Restart(ParticleSystem s) => s.ResetState(this);
        public override ulong WrittenFields => Mask(Field.Position) | Mask(Field.PositionPrevious) | Mask(Field.HitboxOffsetPosition);

        public override void Initialize(ParticleSystem s, int first)
        {
            var state = s.State<State>(this);
            if (!state.Ready)
            {
                state.Ready = true;
                state.CP = pairs ? path.Start : 0f;
                state.Step = count <= 1f ? 0f : 1f / (count - 1f);
                if (pairs && path.End - path.Start > 1 && count > 1f) state.CPStep = state.Step *= path.End - path.Start;
            }
            var b = s.Particles;
            var pos = b.Vectors(Field.Position);
            var prev = b.Vectors(Field.PositionPrevious);
            var saved = save ? b.Vectors(Field.HitboxOffsetPosition) : null;
            var times = b.Floats(Field.CreationTime);
            bool hasCachedPoints = false;
            int cachedFrom = -1, cachedTo = -1;
            float cachedTime = 0f;
            (Vector3 start, Vector3 mid, Vector3 end) cachedPoints = default;
            for (int i = first; i < b.Count; i++)
            {
                float t = state.T, cp = state.CP;
                int from = path.Start, to = path.End;
                if (pairs)
                {
                    if ((int)cp > path.End || (int)cp < path.Start)
                    {
                        if (loop) state.CP = cp = path.Start;
                        else
                        {
                            state.CPStep = -state.CPStep; state.Step = -state.Step; state.Wrap = -state.Wrap;
                            state.CP = cp += 2f * state.CPStep; state.T = t += 2f * state.Step;
                        }
                    }
                    from = (int)cp;
                    to = from == path.End ? from : from + 1;
                }
                if (t > 1.0000001f || t < 0f)
                {
                    if (loop || pairs) state.T = t += state.Wrap;
                    else { state.Step = -state.Step; state.Wrap = -state.Wrap; state.T = t += 2f * state.Step; }
                }
                float ct = times[i];
                if (!hasCachedPoints || from != cachedFrom || to != cachedTo || ct != cachedTime)
                {
                    cachedFrom = from; cachedTo = to; cachedTime = ct;
                    cachedPoints = path.Points(s, from, to, ct);
                    hasCachedPoints = true;
                }
                var position = ParticlePath.Evaluate(cachedPoints, t);
                if (save) saved[i] = new Vector3(t, from, to);
                position += new Vector3(s.Random.Between(-jitter, jitter), s.Random.Between(-jitter, jitter), s.Random.Between(-jitter, jitter));
                pos[i] = prev[i] = position;
                state.T += state.Step;
                state.CP += state.CPStep;
            }
        }
    }

    sealed class CreateSequentialPathV2 : Initializer
    {
        readonly FloatInput maxDistance, numToAssign;
        readonly bool loop, cpPairs, saveOffset;
        readonly ParticlePath path;
        readonly int spanLength, spanDirection;
        sealed class State : IReusableState
        {
            public float Parameter, Step, Count = float.NaN;
            public void Reset() { Parameter = Step = 0f; Count = float.NaN; }
        }

        public CreateSequentialPathV2(Kv kv) : base(kv)
        {
            AllocateStateSlot();
            maxDistance = kv.FloatInput("m_fMaxDistance", 0f);
            numToAssign = kv.FloatInput("m_flNumToAssign", 100f);
            loop = kv.Bool("m_bLoop", true);
            cpPairs = kv.Bool("m_bCPPairs");
            saveOffset = kv.Bool("m_bSaveOffset");
            path = new ParticlePath(kv);
            spanDirection = path.End >= path.Start ? 1 : -1;
            spanLength = cpPairs ? Math.Abs(path.End - path.Start) : 1;
            if (spanLength <= 1) cpPairs = false;
        }

        public override void Restart(ParticleSystem s) => s.ResetState(this);
        public override ulong WrittenFields => Mask(Field.Position) | Mask(Field.PositionPrevious) | Mask(Field.HitboxOffsetPosition);

        public override void Initialize(ParticleSystem s, int first)
        {
            var state = s.State<State>(this);
            float count = numToAssign.Eval(s);
            if (count != state.Count)
            {
                state.Count = count;
                state.Step = count > 1f ? 1f / (count - 1f) : 0f;
                if (cpPairs && spanLength > 1) state.Step *= spanLength;
            }
            var delta = s.ControlPointRef(path.Start).Position - s.ControlPointRef(path.End).Position;
            bool distinct = !cpPairs || !loop || MathF.Abs(delta.X) > 0.001f || MathF.Abs(delta.Y) > 0.001f || MathF.Abs(delta.Z) > 0.001f;
            var b = s.Particles;
            var pos = b.Vectors(Field.Position);
            var prev = b.Vectors(Field.PositionPrevious);
            var offsets = saveOffset ? b.Vectors(Field.HitboxOffsetPosition) : null;
            var times = b.Floats(Field.CreationTime);
            bool jitterPer = maxDistance.IsPerParticle;
            float constJitter = jitterPer ? 0f : maxDistance.Eval(s);
            int cachedStart = -1, cachedEnd = -1;
            (Vector3 start, Vector3 mid, Vector3 end) points = default;
            for (int i = first; i < b.Count; i++)
            {
                float t = state.Parameter;
                int start = path.Start, end = path.End;
                if (cpPairs)
                {
                    start += (int)t * spanDirection;
                    end = start + spanDirection;
                    t -= (int)t;
                    if (spanDirection * (spanDirection + start - path.End) >= 1) { end = path.End; start = end - spanDirection; t = 1f; }
                }
                if (start != cachedStart || end != cachedEnd) { cachedStart = start; cachedEnd = end; points = path.Points(s, start, end, times[i]); }
                var position = ParticlePath.Evaluate(points, t);
                if (saveOffset) offsets[i] = new Vector3(t, start, end);
                float jitter = jitterPer ? maxDistance.Eval(s, i) : constJitter;
                position += new Vector3(s.Random.Between(-jitter, jitter), s.Random.Between(-jitter, jitter), s.Random.Between(-jitter, jitter));
                pos[i] = prev[i] = position;
                float previous = state.Parameter;
                state.Parameter += state.Step;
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

    sealed class CreateAlongPath : Initializer
    {
        readonly FloatInput jitter, parameter;
        readonly bool randomPairs, save;
        readonly ParticlePath path;

        public CreateAlongPath(Kv kv) : base(kv)
        {
            randomPairs = kv.Bool("m_bUseRandomCPs");
            save = kv.Bool("m_bSaveOffset");
            jitter = kv.Raw("m_fMaxDistance") != null ? kv.FloatInput("m_fMaxDistance", 0f) : kv.FloatInput("m_flMaxDistance", 0f);
            var rawT = kv.Raw("m_fT");
            if (rawT is double) parameter = kv.FloatInput("m_fT", 0f);
            else if (rawT is Dictionary<string, object> dict)
            {
                var sub = new Kv(dict);
                if (sub.Has("m_nType")) parameter = kv.FloatInput("m_fT", 0f);
                else if (sub.Has("m_flRandomMin") || sub.Has("m_flRandomMax") || sub.Has("m_bHasRandomSignFlip"))
                {
                    var copy = new Dictionary<string, object>(dict)
                    {
                        ["m_nType"] = "PF_TYPE_RANDOM_UNIFORM",
                        ["m_nRandomMode"] = "PF_RANDOM_MODE_VARYING",
                    };
                    parameter = new FloatInput(new Kv(copy));
                }
            }
            path = new ParticlePath(kv);
        }

        public override ulong WrittenFields => Mask(Field.Position) | Mask(Field.PositionPrevious) | Mask(Field.HitboxOffsetPosition);

        public override void Initialize(ParticleSystem s, int first)
        {
            var b = s.Particles;
            var pos = b.Vectors(Field.Position);
            var prev = s.IsUnwritten(Field.PositionPrevious) ? b.Vectors(Field.PositionPrevious) : null;
            var saved = save ? b.Vectors(Field.HitboxOffsetPosition) : null;
            var times = b.Floats(Field.CreationTime);
            bool jitterPer = jitter.IsPerParticle;
            float constJitter = jitterPer ? 0f : jitter.Eval(s);
            bool paramConst = parameter != null && !parameter.IsPerParticle;
            float constParam = paramConst ? parameter.Eval(s) : 0f;
            bool hasCachedPoints = false;
            int cachedFrom = -1, cachedTo = -1;
            float cachedTime = 0f;
            (Vector3 start, Vector3 mid, Vector3 end) cachedPoints = default;
            for (int i = first; i < b.Count; i++)
            {
                int from = path.Start, to = path.End;
                if (randomPairs) { to = from + 1 + (int)(s.Random.Next01() * (to - from)); from = to - 1; }
                float t = parameter == null ? s.Random.Next01() : (paramConst ? constParam : parameter.Eval(s, i));
                float distance = jitterPer ? jitter.Eval(s, i) : constJitter;
                float ct = times[i];
                if (!hasCachedPoints || from != cachedFrom || to != cachedTo || ct != cachedTime)
                {
                    cachedFrom = from; cachedTo = to; cachedTime = ct;
                    cachedPoints = path.Points(s, from, to, ct);
                    hasCachedPoints = true;
                }
                var p = ParticlePath.Evaluate(cachedPoints, t);
                p += new Vector3(s.Random.Between(-distance, distance), s.Random.Between(-distance, distance), s.Random.Between(-distance, distance));
                pos[i] = p;
                if (prev != null) prev[i] = p;
                if (save) saved[i] = new Vector3(t, from, to);
            }
        }
    }

    sealed class PointList : Initializer
    {
        readonly Field field;
        readonly bool usePath, closed;
        readonly int count;
        readonly (int cp, bool local, Vector3 offset)[] points;

        public PointList(Kv kv) : base(kv)
        {
            field = kv.Field("m_nFieldOutput", Field.Position);
            count = kv.Int("m_nNumPointsAlongPath", 20);
            usePath = kv.Bool("m_bPlaceAlongPath");
            closed = kv.Bool("m_bClosedLoop");
            points = kv.List("m_pointList").OfType<Dictionary<string, object>>().Select(d =>
            {
                var p = new Kv(d);
                return (p.Int("m_nControlPoint"), p.Bool("m_bLocalCoords"), p.Vec("m_vOffset"));
            }).ToArray();
        }

        public override ulong WrittenFields => Mask(field) | (field == Field.Position ? Mask(Field.PositionPrevious) : 0UL);

        public override void Initialize(ParticleSystem s, int first)
        {
            if (!Fields.IsVector(field) || points.Length == 0) return;
            int nPts = points.Length;
            var positions = PMath.VecScratch(nPts);
            for (int k = 0; k < nPts; k++)
            {
                var p = points[k];
                ref readonly var cpRef = ref s.ControlPointRef(p.cp);
                positions[k] = p.local ? Vector3.Transform(p.offset, cpRef.Transform) : cpRef.Position + p.offset;
            }
            int segments = closed ? nPts : nPts - 1;
            float length = 0f;
            for (int i = 1; i <= segments; i++) length += Vector3.Distance(positions[i - 1], positions[i % nPts]);
            var b = s.Particles;
            var output = b.Vectors(field);
            var prev = field == Field.Position ? b.Vectors(Field.PositionPrevious) : null;
            for (int i = first; i < b.Count; i++)
            {
                if (!usePath || nPts == 1)
                {
                    output[i] = positions[i % nPts];
                    if (prev != null) prev[i] = output[i];
                    continue;
                }
                if (count <= 1) continue;
                float target = (i % count) * length / (count - 1f), reached = 0f;
                for (int j = 1; j <= segments; j++)
                {
                    var start = positions[j - 1];
                    var end = positions[j % nPts];
                    float segmentEnd = reached + Vector3.Distance(start, end);
                    if (segmentEnd >= target || j == segments)
                    {
                        output[i] = Vector3.Lerp(start, end, PMath.RemapValClamped(target, reached, segmentEnd, 0f, 1f));
                        if (prev != null) prev[i] = output[i];
                        break;
                    }
                    reached = segmentEnd;
                }
            }
        }
    }

    sealed class PositionWarp : Initializer
    {
        readonly VectorInput min, max;
        readonly int cp, radiusComponent, scaleCp;
        readonly float warpTime, warpStart, prevScale;
        readonly bool invert, useCount;
        sealed class State : IReusableState { public int Count; public void Reset() => Count = 0; }

        internal override int ScaleControlPoint => scaleCp;
        public override void Restart(ParticleSystem s) => s.ResetState(this);

        public PositionWarp(Kv kv) : base(kv)
        {
            min = kv.VectorInput("m_vecWarpMin", Vector3.One);
            max = kv.VectorInput("m_vecWarpMax", Vector3.One);
            cp = kv.Int("m_nControlPointNumber");
            scaleCp = kv.Int("m_nScaleControlPointNumber", -1);
            radiusComponent = Math.Clamp(kv.Int("m_nRadiusComponent", -1), -1, 2);
            warpTime = kv.Float("m_flWarpTime");
            warpStart = kv.Float("m_flWarpStartTime");
            prevScale = kv.Float("m_flPrevPosScale", 1f);
            invert = kv.Bool("m_bInvertWarp");
            useCount = kv.Bool("m_bUseCount");
            if (warpTime != 0f && useCount) AllocateStateSlot();
        }

        public override ulong WrittenFields => Mask(Field.Position) | Mask(Field.PositionPrevious) | Mask(Field.Radius);

        public override void Initialize(ParticleSystem s, int first)
        {
            var a = min.Eval(s);
            var z = max.Eval(s);
            if (invert) (a, z) = (z, a);
            if (scaleCp >= 0) { var scale = s.ControlPointRef(scaleCp).Position; a *= scale; z *= scale; }
            var state = warpTime != 0f && useCount ? s.State<State>(this) : null;
            var b = s.Particles;
            var positions = b.Vectors(Field.Position);
            var previous = b.Vectors(Field.PositionPrevious);
            var radii = radiusComponent >= 0 ? b.Floats(Field.Radius) : null;
            var times = b.Floats(Field.CreationTime);
            bool hasLastFrame = false;
            float lastTime = 0f;
            Matrix4x4 frame = default, toLocal = default;
            Vector3 origin = default;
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
                    warp = Vector3.Lerp(a, z, PMath.RemapValClamped(input, start, start + warpTime, 0f, 1f));
                }
                float ct = times[i];
                if (!hasLastFrame || ct != lastTime)
                {
                    lastTime = ct;
                    frame = s.ControlPointTransformAt(cp, ct);
                    origin = frame.Translation;
                    var rotation = frame;
                    rotation.Translation = Vector3.Zero;
                    toLocal = Matrix4x4.Transpose(rotation);
                    hasLastFrame = true;
                }
                positions[i] = Vector3.Transform(Vector3.TransformNormal(positions[i] - origin, toLocal) * warp, frame);
                previous[i] = Vector3.Transform(Vector3.TransformNormal(previous[i] - origin, toLocal) * warp * prevScale, frame);
                if (radiusComponent >= 0) radii[i] *= radiusComponent == 0 ? warp.X : radiusComponent == 1 ? warp.Y : warp.Z;
            }
        }
    }
}
