using System;
using System.Numerics;

namespace Fbt.Vfx
{
    /// <summary>VRF InstantaneousEmitter: one burst at the start time, or bursts per killed parent particle.</summary>
    sealed class InstantaneousEmitter : Emitter
    {
        readonly FloatInput count, startTime, parentParticleScale;
        readonly int maxPerFrame;
        readonly float initFromKilledParent;
        readonly bool readsParent;
        sealed class State : IReusableState
        {
            public int Remaining;
            public float EmitTime = -1f, TimeBase;
            public bool BurstComputed, EventBurstSettled, Stopped;
            public void Reset()
            {
                Remaining = 0;
                EmitTime = -1f;
                TimeBase = 0f;
                BurstComputed = EventBurstSettled = Stopped = false;
            }
        }

        public InstantaneousEmitter(Kv kv) : base(kv)
        {
            AllocateStateSlot();
            count = kv.FloatInput("m_nParticlesToEmit", 100f);
            startTime = kv.FloatInput("m_flStartTime", 0f);
            parentParticleScale = kv.FloatInput("m_flParentParticleScale", -1f);
            maxPerFrame = kv.Int("m_nMaxEmittedPerFrame", -1);
            initFromKilledParent = kv.Float("m_flInitFromKilledParentParticles");
            readsParent = initFromKilledParent > 0f || !parentParticleScale.IsLiteral || parentParticleScale.Eval(null) != -1f;
            // shortcut: snapshot emission (m_nSnapshotControlPoint) and m_nEventType other than killed are not ported; both stay in the field audit when set.
        }

        public override bool EmitsOnParentKill => initFromKilledParent > 0f;
        internal override bool ReadsParentParticles => readsParent;

        public override bool MayCreateMoreParticles(ParticleSystem s)
        {
            var st = s.State<State>(this);
            if (st.Stopped) return false;
            if (EmitsOnParentKill) return !st.EventBurstSettled || st.Remaining > 0;
            return !st.BurstComputed || st.Remaining > 0;
        }

        public override void StopEmission(ParticleSystem s) => s.State<State>(this).Stopped = true;

        public override void Restart(ParticleSystem s)
        {
            s.ResetState(this);
            s.State<State>(this).TimeBase = s.IsEndCapChild ? 0f : s.Age;
        }

        void Update(ParticleSystem s, State st)
        {
            float time = s.Age;
            if (EmitsOnParentKill)
            {
                int burst = (int)count.Eval(s);
                st.Remaining = (int)(s.EmitterEventCount * (burst * initFromKilledParent));
                st.EmitTime = time;
                if (count.IsLiteral && time > 0f) st.EventBurstSettled = true;
                return;
            }
            st.EmitTime = st.TimeBase + startTime.Eval(s);
            if (st.EmitTime > time || st.BurstComputed) return;
            float scale = 1f;
            if (s.Parent != null)
            {
                float parentScale = parentParticleScale.Eval(s);
                if (parentScale != -1f) scale = s.Parent.Particles.Count * parentScale;
            }
            st.Remaining = Math.Max((int)(scale * count.Eval(s)), 0);
            st.BurstComputed = true;
        }

        public override void Emit(ParticleSystem s, float strength)
        {
            var st = s.State<State>(this);
            if (st.Stopped) return;
            Update(s, st);
            if (st.EmitTime > s.Age || st.Remaining <= 0) return;
            int cap = maxPerFrame >= 0 ? maxPerFrame : s.Particles.Capacity;
            int claimed = Math.Min(cap, st.Remaining);
            st.Remaining -= claimed;
            int n = Math.Min(s.FreeSlots, (int)(claimed * strength));
            for (int k = 0; k < n; k++) s.AddParticle(st.EmitTime);
        }

        public override float ResimulateFrom(ParticleSystem s, float time) =>
            EmitsOnParentKill || startTime.Eval(s) >= time ? time : 0f;
    }

    /// <summary>VRF ContinuousEmitter: a rate over an emission window, creation times spread over each step.</summary>
    sealed class ContinuousEmitter : Emitter
    {
        const double FlushEpsilon = 0.001;
        readonly FloatInput rate, startTime, duration;
        readonly float emissionScale, scalePerParentParticle;
        readonly bool initFromKilledParent, forceFirst, forceLast;
        readonly int limitPerUpdate;
        readonly bool steadyRateCanBePositive = true;
        readonly float steadyTime;
        sealed class State : IReusableState
        {
            public double Accumulator;
            public long Emitted;
            public float WindowStart = -1f, Duration, TimeBase;
            public bool Stopped, ForcePending;
            public void Reset()
            {
                Accumulator = 0d;
                Emitted = 0;
                WindowStart = -1f;
                Duration = TimeBase = 0f;
                Stopped = ForcePending = false;
            }
        }

        public ContinuousEmitter(Kv kv, int behaviorVersion) : base(kv)
        {
            AllocateStateSlot();
            rate = kv.FloatInput("m_flEmitRate", 100f);
            startTime = kv.FloatInput("m_flStartTime", 0f);
            duration = kv.FloatInput("m_flEmissionDuration", 0f);
            if (behaviorVersion < 2) emissionScale = Math.Max(0f, kv.Float("m_flEmissionScale"));
            else kv.Ignore("m_flEmissionScale", "VRF reads it only below behavior version 2");
            scalePerParentParticle = kv.Float("m_flScalePerParentParticle");
            initFromKilledParent = kv.Bool("m_bInitFromKilledParentParticles");
            limitPerUpdate = kv.Int("m_nLimitPerUpdate");
            forceFirst = kv.Bool("m_bForceEmitOnFirstUpdate");
            forceLast = kv.Bool("m_bForceEmitOnLastUpdate");
            if (rate.TryGetSteadyState(out float t, out float value)) { steadyTime = t; steadyRateCanBePositive = value > 0f; }
        }

        public override bool EmitsOnParentKill => initFromKilledParent;
        internal override bool ReadsParentParticles => initFromKilledParent || scalePerParentParticle > 0f;

        bool IsFinite(State st) => st.Duration != 0f || !steadyRateCanBePositive;

        float EmitSpan(State st) => steadyRateCanBePositive ? st.Duration
            : st.Duration == 0f ? steadyTime : Math.Min(st.Duration, steadyTime);

        public override void StopEmission(ParticleSystem s)
        {
            var st = Get(s);
            if (forceLast) st.ForcePending = true;
            st.Stopped = true;
        }

        State Get(ParticleSystem s) => s.State<State>(this);

        public override void Restart(ParticleSystem s)
        {
            var st = Get(s);
            st.Stopped = false;
            st.ForcePending = false;
            st.Duration = duration.Eval(s);
            if (!IsFinite(st)) return;
            float timeBase = s.IsEndCapChild ? 0f : s.Age;
            st.WindowStart = timeBase + startTime.Eval(s);
            st.Accumulator = 0d;
            st.Emitted = 0;
            st.TimeBase = timeBase;
        }

        internal void ClearPendingEndCapEmit(ParticleSystem s) => Get(s).ForcePending = false;

        public override bool MayCreateMoreParticles(ParticleSystem s)
        {
            var st = Get(s);
            if (st.ForcePending && s.InEndCap
                && (!RunsInCurrentPhase(s) || IsPastFadeOut(s) || (st.Duration != 0f && s.Age - s.FrameTime > st.WindowStart + st.Duration)))
                st.ForcePending = false;
            if (st.Stopped && !st.ForcePending) return false;
            if (st.WindowStart == -1f) return !s.InEndCap || s.Age <= 2f;
            if (initFromKilledParent || IsPastFadeOut(s)) return false;
            if (st.Duration != 0f && s.Age - s.FrameTime > st.WindowStart + st.Duration) return false;
            return steadyRateCanBePositive || s.Age <= st.WindowStart + steadyTime;
        }

        public override void Emit(ParticleSystem s, float strength)
        {
            var st = Get(s);
            st.Duration = duration.Eval(s);
            float start = st.TimeBase + startTime.Eval(s);
            st.WindowStart = start;
            float time = s.Age, step = s.FrameTime;
            if (start > time) { if (s.InEndCap) st.ForcePending = false; return; }
            // A rate driven by the collection age is read at the age since the window started.
            float r = Math.Max(0f, strength * (rate.IsCollectionAge ? rate.AtAge(s.Age - start) : rate.Eval(s)));
            if (r <= 0f) { if (s.InEndCap) st.ForcePending = false; return; }

            double previous, current = time, span, budget;
            if (initFromKilledParent)
            {
                int events = s.EmitterEventCount;
                if (events == 0) { if (s.InEndCap) st.ForcePending = false; return; }
                if (IsFinite(st)) current = Math.Min(Math.Max(current, start), start + EmitSpan(st));
                previous = current;
                span = 0d;
                budget = events;
            }
            else
            {
                if (scalePerParentParticle > 0f)
                    r *= s.Parent != null ? s.Parent.Particles.Count * scalePerParentParticle : scalePerParentParticle;
                else if (emissionScale > 0f)
                    r *= (s.HighestControlPoint + 1) * emissionScale;
                if (r <= 0f || (st.Stopped && !st.ForcePending) || IsPastFadeOut(s)) { if (s.InEndCap) st.ForcePending = false; return; }
                if (st.Duration != 0f && time - step > start + st.Duration) { if (s.InEndCap) st.ForcePending = false; return; }
                previous = s.StepStartAge;
                if (IsFinite(st))
                {
                    previous = Math.Max(previous, start);
                    current = Math.Min(current, start + EmitSpan(st));
                }
                span = Math.Min(current - previous, step);
                budget = Math.Max(0d, r * span);
            }

            st.Accumulator += budget;
            int n = Math.Max(0, (int)Math.Floor(st.Accumulator + FlushEpsilon) - (int)st.Emitted);
            if (forceFirst && time - step == 0f) n = Math.Max(n, 1);
            if (st.ForcePending) { st.ForcePending = false; n = Math.Max(n, 1); }
            if (limitPerUpdate > 0) n = Math.Min(n, limitPerUpdate);
            if (n <= 0) return;
            st.Emitted += n;
            n = Math.Min(n, s.FreeSlots);
            if (n <= 0) return;

            float creationStep = (float)(span / n);
            float creationTime = (float)(creationStep + previous);
            float currentTime = (float)current;
            for (int k = 0; k < n; k++)
            {
                float particleTime = Math.Min(creationTime, currentTime);
                s.AddParticle(particleTime);
                creationTime = particleTime + creationStep;
            }
        }

        public override float ResimulateFrom(ParticleSystem s, float time)
        {
            var st = Get(s);
            float start = startTime.Eval(s);
            if (start >= time || initFromKilledParent) return time;
            float from = 0f;
            if (IsFinite(st)) from = Math.Max(start, from);
            return time - Math.Min(time - from, 4f);
        }
    }

    sealed class MaintainEmitter : Emitter
    {
        readonly FloatInput count, duration, scale;
        readonly float start, rate;
        readonly bool instant, final;
        sealed class State : IReusableState
        {
            public float TimeBase, Budget;
            public bool Stopped, FinalPending;
            public void Reset() { TimeBase = Budget = 0f; Stopped = FinalPending = false; }
        }

        public MaintainEmitter(Kv kv) : base(kv)
        {
            AllocateStateSlot();
            count = kv.FloatInput("m_nParticlesToMaintain", 100f);
            duration = kv.FloatInput("m_flEmissionDuration", 0f);
            scale = kv.FloatInput("m_flScale", 1f);
            start = kv.Float("m_flStartTime");
            rate = kv.Float("m_flEmissionRate", -1f);
            instant = kv.Bool("m_bEmitInstantaneously");
            final = kv.Bool("m_bFinalEmitOnStop");
            // shortcut: compiled particle snapshots are not loaded; add snapshot counts when an effect binds one.
            kv.Ignore("m_nSnapshotControlPoint", "No particle snapshot binding; use authored count.");
            kv.Ignore("m_strSnapshotSubset", "No particle snapshot binding; use authored count.");
        }

        public override void Restart(ParticleSystem s)
        {
            s.ResetState(this);
            s.State<State>(this).TimeBase = s.IsEndCapChild ? 0f : s.Age;
        }

        public override void StopEmission(ParticleSystem s)
        {
            var state = s.State<State>(this);
            state.Budget = 0f;
            if (final) state.FinalPending = true; else state.Stopped = true;
        }

        internal void ClearPendingEndCapEmit(ParticleSystem s)
        {
            var state = s.State<State>(this);
            if (!state.FinalPending) return;
            state.FinalPending = false;
            state.Stopped = true;
        }

        public override bool MayCreateMoreParticles(ParticleSystem s)
        {
            var state = s.State<State>(this);
            if (state.FinalPending && s.InEndCap && !RunsInCurrentPhase(s))
            {
                state.FinalPending = false;
                state.Stopped = true;
            }
            float d = duration.Eval(s);
            return !state.Stopped && !IsPastFadeOut(s) && (d == 0f || s.Age - s.FrameTime <= d + state.TimeBase + start);
        }

        public override void Emit(ParticleSystem s, float strength)
        {
            var state = s.State<State>(this);
            if (state.Stopped) return;
            if (state.FinalPending) { state.Stopped = true; state.FinalPending = false; }
            float from = state.TimeBase + start, time = s.Age;
            if (from > time) return;
            int target = Math.Max(0, (int)((int)count.Eval(s) * scale.Eval(s)));
            int n = target - s.Particles.Count;
            float d = duration.Eval(s);
            if (n <= 0 || d != 0f && time - s.FrameTime > d + from) return;
            if (rate > 0f)
            {
                float budget = Math.Clamp(rate * s.FrameTime, 0f, n) + state.Budget;
                n = (int)budget;
                state.Budget = budget - n;
            }
            n = Math.Clamp(n, 0, s.FreeSlots);
            if (n == 0) return;
            float creation = Math.Max(s.StepStartAge, from);
            float spacing = !instant || rate > 0f ? (time - creation) / n : 0f;
            for (int i = 0; i < n; i++) { creation = Math.Min(creation, time); s.AddParticle(creation); creation += spacing; }
        }
    }

    sealed class NoiseEmitter : Emitter
    {
        readonly FloatInput duration, start, noiseScale, min, max;
        readonly float offset, emissionScale, worldScale, worldTimeScale;
        readonly bool absolute, inverted;
        readonly int scaleCP, scaleField, worldCP;
        readonly Vector3 locationOffset;
        sealed class State : IReusableState
        {
            public double Total = 1d;
            public long Emitted;
            public float TimeBase;
            public bool Stopped;
            public void Reset() { Total = 1d; Emitted = 0; TimeBase = 0f; Stopped = false; }
        }

        internal override int ScaleControlPoint => scaleCP;

        public NoiseEmitter(Kv kv, int version) : base(kv)
        {
            AllocateStateSlot();
            duration = kv.FloatInput("m_flEmissionDuration", 0f);
            start = kv.FloatInput("m_flStartTime", 0f);
            noiseScale = kv.FloatInput("m_flNoiseScale", 0.1f);
            min = kv.FloatInput("m_flOutputMin", 0f);
            max = kv.FloatInput("m_flOutputMax", 100f);
            offset = kv.Float("m_flOffset");
            absolute = kv.Bool("m_bAbsVal");
            inverted = kv.Bool("m_bAbsValInv");
            if (version < 2) emissionScale = Math.Max(0f, kv.Float("m_flEmissionScale"));
            else kv.Ignore("m_flEmissionScale", "only read below behavior version 2 in VRF");
            scaleCP = kv.Int("m_nScaleControlPoint", -1);
            scaleField = kv.Int("m_nScaleControlPointField");
            worldCP = kv.Int("m_nWorldNoisePoint", -1);
            worldScale = kv.Float("m_flWorldNoiseScale", 0.001f);
            locationOffset = kv.Vec("m_vecOffsetLoc");
            worldTimeScale = kv.Float("m_flWorldTimeScale");
        }

        public override void Restart(ParticleSystem s)
        {
            s.ResetState(this);
            if (Math.Max(0f, duration.Eval(s)) != 0f) s.State<State>(this).TimeBase = s.IsEndCapChild ? 0f : s.Age;
        }

        public override void StopEmission(ParticleSystem s) => s.State<State>(this).Stopped = true;

        public override bool MayCreateMoreParticles(ParticleSystem s)
        {
            var state = s.State<State>(this);
            float length = Math.Max(0f, duration.Eval(s));
            return !state.Stopped && !IsPastFadeOut(s) && !(length != 0f && s.Age - s.FrameTime > state.TimeBase + start.Eval(s) + length);
        }

        public override void Emit(ParticleSystem s, float strength)
        {
            var state = s.State<State>(this);
            float amplitude = absolute ? 1f : 0.5f;
            var position = worldCP < 0 ? Vector3.Zero : (s.ControlPointRef(worldCP).Position + locationOffset) * worldScale;
            // shortcut: collection age substitutes world time; upgrade with a shared VFX world clock.
            float time = (offset + s.Age) * noiseScale.Eval(s) + (int)(s.Age * 1000f) * worldTimeScale;
            float noise = Noise.Value3D(position + new Vector3(time));
            if (absolute) noise = MathF.Abs(noise);
            if (inverted) noise = 1f - noise;
            float low = min.Eval(s), span = max.Eval(s) - low;
            float rate = Math.Clamp(span * amplitude * noise + (1f - amplitude) * span + low, 0f, 2147483600f) * strength;
            if (scaleCP >= 0 && scaleField != -1)
            {
                var p = s.ControlPointRef(scaleCP).Position;
                rate *= Math.Max(0f, scaleField == 0 ? p.X : scaleField == 1 ? p.Y : scaleField == 2 ? p.Z : 0f);
            }
            float indexScale = s.HighestControlPoint * emissionScale;
            if (indexScale != 0f) rate *= indexScale;
            float length = Math.Max(0f, duration.Eval(s)), begins = state.TimeBase + start.Eval(s);
            if (rate == 0f || state.Stopped || IsPastFadeOut(s) || begins > s.Age || length != 0f && s.Age - s.FrameTime > begins + length) return;
            float from = s.Age - s.FrameTime, to = s.Age;
            if (length != 0f) { from = Math.Max(begins, from); to = Math.Min(begins + length, to); }
            state.Total += (to - from) * rate;
            long pending = Math.Max(0L, (long)Math.Floor(state.Total) - state.Emitted);
            state.Emitted += pending;
            int count = (int)Math.Min(pending, s.FreeSlots);
            if (count == 0) return;
            float spacing = (to - from) / count, creation = from;
            for (int i = 0; i < count; i++) { creation = Math.Min(creation + spacing, to); s.AddParticle(creation); }
        }
    }
}
