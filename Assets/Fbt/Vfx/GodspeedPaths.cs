// Created by ChatGPT/Codex.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Fbt.Vfx
{
    // VRF CreateSequentialPath (MIT): the pre-v8 path wraps differently from V2.
    sealed class CreateSequentialPath : Initializer
    {
        readonly float jitter, count;
        readonly bool loop, pairs, save;
        readonly ParticlePath path;
        sealed class State { public bool Ready; public float T, CP, Step, CPStep, Wrap = -1f; }
        public CreateSequentialPath(Kv kv) : base(kv)
        {
            jitter = kv.Float("m_fMaxDistance"); count = kv.Float("m_flNumToAssign", 100f);
            loop = kv.Bool("m_bLoop", true); pairs = kv.Bool("m_bCPPairs"); save = kv.Bool("m_bSaveOffset"); path = new ParticlePath(kv);
        }
        // Created by ChatGPT/Codex: a restarted lightning burst starts again at its path's first sample.
        public override void Restart(ParticleSystem s) => s.ResetState(this);
        public override ulong WrittenFields => Mask(Field.Position) | Mask(Field.PositionPrevious) | Mask(Field.HitboxOffsetPosition);
        public override void Initialize(ParticleSystem s, int first)
        {
            var state = s.State<State>(this);
            if (!state.Ready)
            {
                state.Ready = true; state.CP = pairs ? path.Start : 0f;
                state.Step = count <= 1f ? 0f : 1f / (count - 1f);
                if (pairs && path.End - path.Start > 1 && count > 1f) state.CPStep = state.Step *= path.End - path.Start;
            }
            var b = s.Particles; var pos = b.Vectors(Field.Position); var prev = b.Vectors(Field.PositionPrevious);
            var saved = b.Vectors(Field.HitboxOffsetPosition); var times = b.Floats(Field.CreationTime);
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
                    from = (int)cp; to = from == path.End ? from : from + 1;
                }
                if (t > 1.0000001f || t < 0f)
                {
                    if (loop || pairs) state.T = t += state.Wrap;
                    else { state.Step = -state.Step; state.Wrap = -state.Wrap; state.T = t += 2f * state.Step; }
                }
                var position = ParticlePath.Evaluate(path.Points(s, from, to, times[i]), t);
                if (save) saved[i] = new Vector3(t, from, to);
                position += new Vector3(s.Random.Between(-jitter, jitter), s.Random.Between(-jitter, jitter), s.Random.Between(-jitter, jitter));
                pos[i] = prev[i] = position; state.T += state.Step; state.CP += state.CPStep;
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
            randomPairs = kv.Bool("m_bUseRandomCPs"); save = kv.Bool("m_bSaveOffset");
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
            var b = s.Particles; var pos = b.Vectors(Field.Position); var prev = b.Vectors(Field.PositionPrevious);
            var saved = b.Vectors(Field.HitboxOffsetPosition); var times = b.Floats(Field.CreationTime);
            for (int i = first; i < b.Count; i++)
            {
                int from = path.Start, to = path.End;
                if (randomPairs) { to = from + 1 + (int)(s.Random.Next01() * (to - from)); from = to - 1; }
                float t = parameter?.Eval(s, i) ?? s.Random.Next01(), distance = jitter.Eval(s, i);
                var p = ParticlePath.Evaluate(path.Points(s, from, to, times[i]), t);
                p += new Vector3(s.Random.Between(-distance, distance), s.Random.Between(-distance, distance), s.Random.Between(-distance, distance));
                pos[i] = p;
                if (s.IsUnwritten(Field.PositionPrevious)) prev[i] = p;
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
            field = kv.Field("m_nFieldOutput", Field.Position); count = kv.Int("m_nNumPointsAlongPath", 20);
            usePath = kv.Bool("m_bPlaceAlongPath"); closed = kv.Bool("m_bClosedLoop");
            points = kv.List("m_pointList").OfType<Dictionary<string, object>>().Select(d =>
            { var p = new Kv(d); return (p.Int("m_nControlPoint"), p.Bool("m_bLocalCoords"), p.Vec("m_vOffset")); }).ToArray();
        }
        public override ulong WrittenFields => Mask(field) | (field == Field.Position ? Mask(Field.PositionPrevious) : 0UL);
        public override void Initialize(ParticleSystem s, int first)
        {
            if (!Fields.IsVector(field) || points.Length == 0) return;
            var positions = points.Select(p => p.local ? Vector3.Transform(p.offset, s.ControlPoint(p.cp).Transform) : s.ControlPoint(p.cp).Position + p.offset).ToArray();
            int segments = closed ? points.Length : points.Length - 1;
            float length = 0f;
            for (int i = 1; i <= segments; i++) length += Vector3.Distance(positions[i - 1], positions[i % positions.Length]);
            var b = s.Particles; var output = b.Vectors(field); var prev = field == Field.Position ? b.Vectors(Field.PositionPrevious) : null;
            for (int i = first; i < b.Count; i++)
            {
                if (!usePath || positions.Length == 1)
                { output[i] = positions[i % positions.Length]; if (prev != null) prev[i] = output[i]; continue; }
                if (count <= 1) continue;
                float target = (i % count) * length / (count - 1f), reached = 0f;
                for (int j = 1; j <= segments; j++)
                {
                    var start = positions[j - 1]; var end = positions[j % positions.Length];
                    float segmentEnd = reached + Vector3.Distance(start, end);
                    if (segmentEnd >= target || j == segments)
                    {
                        output[i] = Vector3.Lerp(start, end, Functions.RemapClamped(target, reached, segmentEnd, 0f, 1f));
                        if (prev != null) prev[i] = output[i];
                        break;
                    }
                    reached = segmentEnd;
                }
            }
        }
    }

    sealed class MaintainSequentialPath : Operator
    {
        readonly FloatInput jitter, count, cohesion;
        readonly bool loop, useCount, dynamicCount;
        readonly float tolerance;
        readonly ParticlePath path;
        sealed class State { public int Index, Step = 1; public Vector3 Start = new Vector3(float.MaxValue), End = new Vector3(float.MaxValue); }
        public MaintainSequentialPath(Kv kv) : base(kv)
        {
            jitter = kv.FloatInput("m_fMaxDistance", 0f); count = kv.FloatInput("m_flNumToAssign", 100f); cohesion = kv.FloatInput("m_flCohesionStrength", 1f);
            loop = kv.Bool("m_bLoop", true); useCount = kv.Bool("m_bUseParticleCount");
            dynamicCount = kv.Raw("m_flNumToAssign") is Dictionary<string, object> d && new Kv(d).Str("m_nType", "PF_TYPE_LITERAL") != "PF_TYPE_LITERAL";
            tolerance = kv.Float("m_flTolerance"); path = new ParticlePath(kv);
        }
        public override void Operate(ParticleSystem s, float strength)
        {
            var state = s.State<State>(this); var start = s.ControlPoint(path.Start).Position; var end = s.ControlPoint(path.End).Position;
            if (tolerance > 0f)
            {
                if (Vector3.DistanceSquared(start, state.Start) < tolerance * tolerance && Vector3.DistanceSquared(end, state.End) < tolerance * tolerance) return;
                state.Start = start; state.End = end;
            }
            if (useCount || dynamicCount) state.Index = 0;
            var b = s.Particles; float n = useCount ? b.Count : count.Eval(s), step = n <= 1f ? 0f : 1f / (n - 1f);
            float max = jitter.Eval(s), retention = 1f - cohesion.Eval(s);
            var curve = path.Points(s, path.Start, path.End, s.Age);
            var pos = b.Vectors(Field.Position); var prev = b.Vectors(Field.PositionPrevious);
            for (int i = 0; i < b.Count; i++)
            {
                int slot = state.Index;
                if (slot >= n || slot < 0)
                {
                    if (loop) state.Index = slot = 0;
                    else { state.Step = -state.Step; state.Index = slot = Math.Max(Math.Min(slot, (int)n - 1), 1); }
                }
                var target = ParticlePath.Evaluate(curve, slot * step);
                pos[i] = Pull(pos[i], target, max, retention); prev[i] = Pull(prev[i], target, max, retention); state.Index += state.Step;
            }
        }
        static Vector3 Pull(Vector3 position, Vector3 target, float max, float retention)
        { var offset = position - target; float length = offset.Length(); return length > 0f ? target + offset / length * (Math.Min(length, max) * retention) : target; }
    }

    sealed class LockToSavedSequentialPath : Operator
    {
        readonly ParticlePath path;
        readonly bool pairs, v2;
        sealed class State : IReusableState
        {
            public readonly (Vector3 start, Vector3 mid, Vector3 end)?[] Previous = new (Vector3, Vector3, Vector3)?[ParticleSystem.MaxControlPoints];
            public readonly (Vector3 start, Vector3 mid, Vector3 end)?[] Current = new (Vector3, Vector3, Vector3)?[ParticleSystem.MaxControlPoints];
            public void Reset() => Array.Clear(Previous, 0, Previous.Length);
        }
        public LockToSavedSequentialPath(Kv kv, bool version2) : base(kv)
        { path = new ParticlePath(kv); pairs = kv.Bool("m_bCPPairs"); v2 = version2; if (v2 && Math.Abs(path.End - path.Start) <= 1) pairs = false; }
        public override void Restart(ParticleSystem s) => s.ResetState(this);
        public override void Operate(ParticleSystem s, float strength)
        {
            if (s.FrameTime <= 0f) return;
            var state = s.State<State>(this);
            var current = state.Current;
            Array.Clear(current, 0, current.Length);
            var b = s.Particles; var pos = b.Vectors(Field.Position); var prev = b.Vectors(Field.PositionPrevious); var saved = b.Vectors(Field.HitboxOffsetPosition);
            if (!v2)
                for (int i = 0, n = pairs ? Math.Max(path.End - path.Start, 1) : 1; i < n; i++)
                {
                    int from = pairs ? path.Start + i : path.Start, to = pairs ? from + 1 : path.End;
                    current[i] = path.Points(s, from, to, s.Age);
                    if (!state.Previous[i].HasValue) state.Previous[i] = path.Points(s, from, to, s.Age - s.FrameTime);
                }
            for (int i = 0; i < b.Count; i++)
            {
                int from = Math.Clamp((int)saved[i].Y, 0, ParticleSystem.MaxControlPoints - 1);
                int slot = v2 ? from : pairs ? Math.Clamp(from - path.Start, 0, Math.Max(path.End - path.Start, 1) - 1) : 0;
                if (!current[slot].HasValue)
                {
                    int to = pairs ? (int)saved[i].Z : path.End;
                    current[slot] = path.Points(s, from, to, s.Age);
                    if (!state.Previous[slot].HasValue) state.Previous[slot] = path.Points(s, from, to, s.Age - s.FrameTime);
                }
                var delta = (ParticlePath.Evaluate(current[slot].Value, saved[i].X) - ParticlePath.Evaluate(state.Previous[slot].Value, saved[i].X))
                    * (Math.Min(s.ParticleAge(i), s.FrameTime) / s.FrameTime);
                pos[i] += delta; prev[i] += delta;
            }
            Array.Copy(current, state.Previous, current.Length);
        }
    }

    sealed class DampenToCP : Operator
    {
        readonly int cp; readonly float range, scale;
        public DampenToCP(Kv kv) : base(kv) { cp = kv.Int("m_nControlPointNumber"); range = kv.Float("m_flRange", 100f); scale = kv.Float("m_flScale", 1f); }
        public override void Operate(ParticleSystem s, float strength)
        {
            if (range <= 0f) return;
            var b = s.Particles; var pos = b.Vectors(Field.Position); var prev = b.Vectors(Field.PositionPrevious);
            for (int i = 0; i < b.Count; i++)
            {
                float distance = Vector3.Distance(pos[i], s.ControlPoint(cp).Position);
                if (distance <= range)
                {
                    float factor = distance > 0f || scale > 0f ? MathF.Pow(distance / range, scale) : scale == 0f ? 1f : 0f;
                    if (!float.IsFinite(factor)) factor = 1f;
                    pos[i] = Vector3.Lerp(pos[i], prev[i] + (pos[i] - prev[i]) * factor, strength);
                }
            }
        }
    }
}
