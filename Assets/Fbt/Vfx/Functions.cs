using System;
using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Vfx
{
    /// <summary>
    /// Class name to constructor for every implemented .vpcf function. Behaviour and defaults are
    /// ported from Source2Viewer's open-source particle code (ValveResourceFormat, MIT) file by file.
    /// </summary>
    public static class Functions
    {
        static readonly Dictionary<string, Func<Kv, int, Function>> registry = new Dictionary<string, Func<Kv, int, Function>>
        {
            // Pre-emission
            ["C_OP_SetSimulationRate"] = (kv, v) => new SetSimulationRate(kv),
            ["C_OP_SetSingleControlPointPosition"] = (kv, v) => new SetSingleControlPointPosition(kv),
            ["C_OP_StopAfterCPDuration"] = (kv, v) => new StopAfterCPDuration(kv),
            // Created by ChatGPT/Codex: the original T seal and fading pass trail.
            ["C_OP_RemapSpeedtoCP"] = (kv, v) => new RemapSpeedtoCP(kv),
            ["C_OP_SetControlPointOrientation"] = (kv, v) => new SetControlPointOrientation(kv),
            ["C_OP_MaintainEmitter"] = (kv, v) => new MaintainEmitter(kv),
            ["C_OP_SetPerChildControlPoint"] = (kv, v) => new SetPerChildControlPoint(kv),
            ["C_OP_RestartAfterDuration"] = (kv, v) => new RestartAfterDuration(kv),
            ["C_OP_PinParticleToCP"] = (kv, v) => new PinParticleToCP(kv),
            ["C_OP_RadiusDecay"] = (kv, v) => new RadiusDecay(kv),
            ["C_OP_RemapCPtoScalar"] = (kv, v) => new RemapCPtoScalar(kv),
            // Created by ChatGPT/Codex: Master & Seal pre-emission operators.
            ["C_OP_PlayEndCapWhenFinished"] = (kv, v) => new PlayEndCapWhenFinished(kv),
            ["C_OP_SetCPOrientationToPointAtCP"] = (kv, v) => new SetCPOrientationToPointAtCP(kv),
            ["C_OP_SetControlPointPositions"] = (kv, v) => new SetControlPointPositions(kv),
            ["C_OP_SetParentControlPointsToChildCP"] = (kv, v) => new SetParentControlPointsToChildCP(kv),
            // Emitters
            ["C_OP_InstantaneousEmitter"] = (kv, v) => new InstantaneousEmitter(kv),
            ["C_OP_ContinuousEmitter"] = (kv, v) => new ContinuousEmitter(kv, v),
            // Initializers
            // Created by ChatGPT/Codex: original model placement and animated hitbox/bone following.
            ["C_INIT_CreateOnModel"] = (kv, v) => new CreateOnModel(kv),
            ["C_OP_LockToBone"] = (kv, v) => new LockToBone(kv),
            ["C_INIT_CreateWithinSphereTransform"] = (kv, v) => new CreateWithinSphereTransform(kv),
            // Created by ChatGPT/Codex: vpcf45 sources retain the pre-transform sphere spelling.
            ["C_INIT_CreateWithinSphere"] = (kv, v) => new CreateWithinSphereTransform(kv, legacy: true),
            ["C_INIT_CreateSpiralSphere"] = (kv, v) => new CreateSpiralSphere(kv),
            // Created by ChatGPT/Codex: F-F's path-spanning ropes and flashes.
            ["C_INIT_CreateSequentialPathV2"] = (kv, v) => new CreateSequentialPathV2(kv),
            ["C_INIT_PositionWarp"] = (kv, v) => new PositionWarp(kv),
            ["C_INIT_PositionOffset"] = (kv, v) => new PositionOffset(kv),
            ["C_INIT_InitFloat"] = (kv, v) => new InitFloat(kv),
            ["C_INIT_InitVec"] = (kv, v) => new InitVec(kv),
            ["C_INIT_RandomColor"] = (kv, v) => new RandomColor(kv),
            ["C_INIT_RandomYawFlip"] = (kv, v) => new RandomYawFlip(kv),
            ["C_INIT_RandomSequence"] = (kv, v) => new RandomSequence(kv),
            ["C_INIT_RingWave"] = (kv, v) => new RingWave(kv),
            ["C_INIT_VelocityRandom"] = (kv, v) => new VelocityRandom(kv),
            ["C_INIT_PositionPlaceOnGround"] = (kv, v) => new PositionPlaceOnGround(kv),
            ["C_INIT_InitialVelocityNoise"] = (kv, v) => new InitialVelocityNoise(kv),
            ["C_INIT_RemapParticleCountToScalar"] = (kv, v) => new InitRemapParticleCountToScalar(kv),
            ["C_INIT_CreateFromParentParticles"] = (kv, v) => new CreateFromParentParticles(kv, v),
            ["C_INIT_RadiusFromCPObject"] = (kv, v) => new RadiusFromCPObject(kv),
            ["C_INIT_RemapTransformOrientationToRotations"] = (kv, v) => new RemapTransformOrientationToRotations(kv),
            ["C_INIT_InitialSequenceFromModel"] = (kv, v) => new InitialSequenceFromModel(kv),
            ["C_INIT_Orient2DRelToCP"] = (kv, v) => new Orient2DRelToCP(kv),
            ["C_INIT_NormalAlignToCP"] = (kv, v) => new NormalAlignToCP(kv),
            ["C_OP_Orient2DRelToCP"] = (kv, v) => new Orient2DRelToCPOperator(kv),
            // Created by ChatGPT/Codex: Master & Seal initializers.
            ["C_INIT_AgeNoise"] = (kv, v) => new AgeNoise(kv),
            ["C_INIT_InheritVelocity"] = (kv, v) => new InheritVelocity(kv),
            ["C_INIT_RemapInitialTransformDirectionToRotation"] = (kv, v) => new RemapInitialTransformDirectionToRotation(kv, v),
            // Created by ChatGPT/Codex: Shop & Black Market item initializers.
            ["C_INIT_InitFromParentKilled"] = (kv, v) => new InitFromParentKilled(kv),
            ["C_INIT_InitSkinnedPositionFromCPSnapshot"] = (kv, v) => new InitSkinnedPositionFromCPSnapshot(kv),
            ["C_INIT_RandomNamedModelSequence"] = (kv, v) => new RandomNamedModelSequence(kv),
            ["C_INIT_RemapParticleCountToNamedModelSequenceScalar"] = (kv, v) => new RemapParticleCountToNamedModelSequenceScalar(kv),
            ["C_INIT_RemapInitialDirectionToTransformToVector"] = (kv, v) => new RemapInitialDirectionToTransformToVector(kv),
            ["C_INIT_RemapScalarToVector"] = (kv, v) => new RemapScalarToVector(kv),
            // Created by ChatGPT/Codex: Godspeed's authored route and lightning paths.
            ["C_INIT_CreateSequentialPath"] = (kv, v) => new CreateSequentialPath(kv),
            ["C_INIT_CreateAlongPath"] = (kv, v) => new CreateAlongPath(kv),
            ["C_INIT_PointList"] = (kv, v) => new PointList(kv),
            ["C_OP_MaintainSequentialPath"] = (kv, v) => new MaintainSequentialPath(kv),
            ["C_OP_LockToSavedSequentialPath"] = (kv, v) => new LockToSavedSequentialPath(kv, false),
            ["C_OP_LockToSavedSequentialPathV2"] = (kv, v) => new LockToSavedSequentialPath(kv, true),
            ["C_OP_DampenToCP"] = (kv, v) => new DampenToCP(kv),
            // Created by ChatGPT/Codex: lightning sizes, endcap fades and inherited spark streams.
            ["C_INIT_DistanceToCPInit"] = (kv, v) => new DistanceToCPInit(kv),
            ["C_INIT_RandomSecondSequence"] = (kv, v) => new RandomSecondSequence(kv),
            ["C_INIT_InheritFromParentParticles"] = (kv, v) => new InheritParentInitializer(kv, v),
            ["C_OP_InheritFromParentParticles"] = (kv, v) => new InheritParentOperator(kv),
            // Created by ChatGPT/Codex: V2 keeps a stable parent binding between frames.
            ["C_OP_InheritFromParentParticlesV2"] = (kv, v) => new InheritParentOperatorV2(kv),
            ["C_OP_DistanceBetweenCPsToCP"] = (kv, v) => new DistanceBetweenCPsToCP(kv),
            ["C_OP_DistanceBetweenTransforms"] = (kv, v) => new DistanceRemap(kv, true),
            // Created by ChatGPT/Codex: authored Source files retain the pre-transform operator names.
            ["C_OP_DistanceBetweenCPs"] = (kv, v) => new DistanceRemap(kv, true),
            ["C_OP_DistanceToTransform"] = (kv, v) => new DistanceRemap(kv, false),
            ["C_OP_RemapSpeed"] = (kv, v) => new RemapSpeed(kv),
            ["C_OP_LerpEndCapScalar"] = (kv, v) => new LerpEndCapScalar(kv),
            // Created by ChatGPT/Codex: beam endpoints, lightning arc noise and curve offsets.
            ["C_INIT_RemapTransformToVector"] = (kv, v) => new RemapTransformToVector(kv),
            ["C_OP_RemapCPtoVector"] = (kv, v) => new RemapCPtoVector(kv),
            ["C_INIT_CreationNoise"] = (kv, v) => new CreationNoise(kv),
            ["C_INIT_CreateInEpitrochoid"] = (kv, v) => new CreateInEpitrochoid(kv),
            ["C_OP_SetRandomControlPointPosition"] = (kv, v) => new SetRandomControlPointPosition(kv),
            ["C_OP_PercentageBetweenTransforms"] = (kv, v) => new PercentageBetweenTransforms(kv),
            // Created by ChatGPT/Codex.
            ["C_OP_PercentageBetweenCPs"] = (kv, v) => new PercentageBetweenTransforms(kv),
            ["C_OP_NoiseEmitter"] = (kv, v) => new NoiseEmitter(kv, v),
            // Operators
            ["C_OP_Decay"] = (kv, v) => new Decay(kv),
            ["C_OP_BasicMovement"] = (kv, v) => new BasicMovement(kv),
            ["C_OP_InterpolateRadius"] = (kv, v) => new InterpolateRadius(kv),
            ["C_OP_FadeInSimple"] = (kv, v) => new FadeInSimple(kv),
            ["C_OP_FadeOutSimple"] = (kv, v) => new FadeOutSimple(kv),
            ["C_OP_ColorInterpolate"] = (kv, v) => new ColorInterpolate(kv),
            ["C_OP_PositionLock"] = (kv, v) => new PositionLock(kv),
            // Created by ChatGPT/Codex: Ikki D's persistent ring follows CP0 and rests on the ground.
            ["C_OP_SetToCP"] = (kv, v) => new SetToCP(kv),
            ["C_OP_MovementPlaceOnGround"] = (kv, v) => new MovementPlaceOnGround(kv),
            ["C_OP_SpinUpdate"] = (kv, v) => new SpinUpdate(kv),
            ["C_OP_Spin"] = (kv, v) => new Spin(kv, Field.Roll),
            ["C_OP_SpinYaw"] = (kv, v) => new Spin(kv, Field.Yaw),
            ["C_OP_SetFloat"] = (kv, v) => new SetFloat(kv),
            ["C_OP_EndCapTimedDecay"] = (kv, v) => new EndCapTimedDecay(kv),
            ["C_OP_RampScalarLinearSimple"] = (kv, v) => new RampScalarLinearSimple(kv),
            ["C_OP_RampScalarLinear"] = (kv, v) => new RampScalarLinear(kv),
            ["C_OP_FadeOut"] = (kv, v) => new FadeOutRandom(kv),
            ["C_OP_FadeIn"] = (kv, v) => new FadeInRandom(kv),
            ["C_OP_FadeAndKill"] = (kv, v) => new FadeAndKill(kv),
            ["C_OP_AlphaDecay"] = (kv, v) => new AlphaDecay(kv),
            ["C_OP_RemapParticleCountToScalar"] = (kv, v) => new RemapParticleCountToScalar(kv),
            ["C_OP_VectorNoise"] = (kv, v) => new VectorNoise(kv),
            ["C_OP_MaxVelocity"] = (kv, v) => new MaxVelocity(kv),
            ["C_OP_SetVec"] = (kv, v) => new SetVec(kv),
            ["C_OP_SetVectorAttributeToVectorExpression"] = (kv, v) => new SetVectorAttributeToVectorExpression(kv),
            ["C_OP_OscillateScalarSimple"] = (kv, v) => new OscillateScalarSimple(kv),
            ["C_OP_OscillateScalar"] = (kv, v) => new OscillateScalar(kv),
            // Created by ChatGPT/Codex: E's rising embers and vertical streak normals.
            ["C_OP_OscillateVector"] = (kv, v) => new OscillateVector(kv),
            ["C_OP_NormalLock"] = (kv, v) => new NormalLock(kv),
            // Created by ChatGPT/Codex: radial normals in the original landing shockwave.
            ["C_OP_RemapDirectionToCPToVector"] = (kv, v) => new RemapDirectionToCPToVector(kv),
            ["C_OP_LerpScalar"] = (kv, v) => new LerpScalar(kv),
            ["C_OP_ClampScalar"] = (kv, v) => new ClampScalar(kv),
            ["C_OP_SetChildControlPoints"] = (kv, v) => new SetChildControlPoints(kv),
            ["C_OP_RemapTransformVisibilityToScalar"] = (kv, v) => new RemapTransformVisibilityToScalar(kv),
            ["C_OP_SetControlPointsToModelParticles"] = (kv, v) => new SetControlPointsToModelParticles(kv),
            // Created by ChatGPT/Codex: Master & Seal simulation operators.
            ["C_OP_CycleScalar"] = (kv, v) => new CycleScalar(kv),
            ["C_OP_DistanceCull"] = (kv, v) => new DistanceCull(kv),
            ["C_OP_MovementRotateParticleAroundAxis"] = (kv, v) => new MovementRotateParticleAroundAxis(kv),
            ["C_OP_MovementSkinnedPositionFromCPSnapshot"] = (kv, v) => new MovementSkinnedPositionFromCPSnapshot(kv),
            ["C_OP_RampScalarSpline"] = (kv, v) => new RampScalarSpline(kv),
            ["C_OP_RampScalarSplineSimple"] = (kv, v) => new RampScalarSplineSimple(kv),
            ["C_OP_RemapTransformOrientationToYaw"] = (kv, v) => new RemapTransformOrientationToYaw(kv),
            ["C_OP_RemapVelocityToVector"] = (kv, v) => new RemapVelocityToVector(kv),
            ["C_OP_SetControlPointsToParticle"] = (kv, v) => new SetControlPointsToParticle(kv),
            // Created by ChatGPT/Codex: Shop & Black Market item operators.
            ["C_OP_MoveToHitbox"] = (kv, v) => new MoveToHitbox(kv),
            ["C_OP_RemapScalar"] = (kv, v) => new RemapScalar(kv),
            ["C_OP_RemapScalarOnceTimed"] = (kv, v) => new RemapScalarOnceTimed(kv),
            ["C_OP_SnapshotRigidSkinToBones"] = (kv, v) => new SnapshotRigidSkinToBones(kv),
            // Force generators
            ["C_OP_AttractToControlPoint"] = (kv, v) => new AttractToControlPoint(kv),
            ["C_OP_RandomForce"] = (kv, v) => new RandomForce(kv),
            ["C_OP_TwistAroundAxis"] = (kv, v) => new TwistAroundAxis(kv, v),
            ["C_OP_CurlNoiseForce"] = (kv, v) => new CurlNoiseForce(kv),
            // Constraints
            ["C_OP_WorldTraceConstraint"] = (kv, v) => new WorldTraceConstraint(kv),
            ["C_OP_PlanarConstraint"] = (kv, v) => new PlanarConstraint(kv),
            // Renderers
            ["C_OP_RenderSprites"] = (kv, v) => new RenderSprites(kv, v),
            ["C_OP_RenderTrails"] = (kv, v) => new RenderTrails(kv, v),
            ["C_OP_RenderRopes"] = (kv, v) => new RenderRopes(kv, v),
            ["C_OP_RenderModels"] = (kv, v) => new RenderModels(kv),
        };

        /// <param name="behaviorVersion">The system's m_nBehaviorVersion, for classes whose parsing depends on it.</param>
        public static Function Create(string className, Kv kv, int behaviorVersion) =>
            className != null && registry.TryGetValue(className, out var make) ? make(kv, behaviorVersion) : null;

        public static bool IsSupported(string className) => className != null && registry.ContainsKey(className);

        internal static int TransformCp(Kv kv, string key = "m_TransformInput") => kv.Sub(key).Int("m_nControlPoint");

        internal static float Apply(string method, float value, float initial, float current, float dt) => method switch
        {
            "PARTICLE_SET_SCALE_INITIAL_VALUE" => initial * value,
            "PARTICLE_SET_ADD_TO_INITIAL_VALUE" => initial + value,
            "PARTICLE_SET_SCALE_CURRENT_VALUE" => current * value,
            "PARTICLE_SET_ADD_TO_CURRENT_VALUE" => current + value,
            // Created by ChatGPT/Codex: scalar remaps ramp on the particle clock, like vector remaps.
            "PARTICLE_SET_RAMP_CURRENT_VALUE" => current + value * dt,
            _ => value,
        };

        internal static float Smoothstep(float a, float b, float x)
        {
            float t = Math.Clamp((x - a) / (b - a == 0f ? 1e-6f : b - a), 0f, 1f);
            return t * t * (3f - 2f * t);
        }

        internal const float Tau = 2f * MathF.PI;

        internal static float Deg(float degrees) => degrees * MathF.PI / 180f;

        internal static float Lerp(float a, float b, float t) => a + (b - a) * t;

        internal static float ClampField(Field f, float v) => Fields.ClampSet(f, v);

        internal static float RemapClamped(float v, float a, float b, float outA, float outB)
        {
            if (a == b) return v >= b ? outB : outA;
            return outA + (outB - outA) * Math.Clamp((v - a) / (b - a), 0f, 1f);
        }

        internal static float Bias(float x, float bias)
        {
            if (bias <= 0f) return 0f;
            if (bias >= 1f) return 1f;
            return x / ((1f / bias - 2f) * (1f - x) + 1f);
        }

        internal static Vector3 ApplyVec(string method, Vector3 value, Vector3 initial, Vector3 current, float dt) => method switch
        {
            "PARTICLE_SET_SCALE_INITIAL_VALUE" => initial * value,
            "PARTICLE_SET_ADD_TO_INITIAL_VALUE" => initial + value,
            "PARTICLE_SET_SCALE_CURRENT_VALUE" => current * value,
            "PARTICLE_SET_ADD_TO_CURRENT_VALUE" => current + value,
            "PARTICLE_SET_RAMP_CURRENT_VALUE" => current + value * dt,
            _ => value,
        };
    }

    // ---------------- Pre-emission ----------------

    sealed class SetSimulationRate : PreEmissionOperator
    {
        readonly FloatInput scale;
        public SetSimulationRate(Kv kv) : base(kv) { scale = kv.FloatInput("m_flSimulationScale", 1f); }
        public override void Restart(ParticleSystem s) => s.ResetState(this);

        public override void Operate(ParticleSystem s, float strength) => s.SimulationRate = scale.Eval(s);
    }

    sealed class SetSingleControlPointPosition : PreEmissionOperator
    {
        readonly int cp;
        readonly VectorInput position;
        readonly bool setOnce;
        readonly TransformInput transform;
        sealed class Done { public bool Value; }

        public SetSingleControlPointPosition(Kv kv) : base(kv)
        {
            cp = kv.Int("m_nCP1", 1);
            position = kv.VectorInput("m_vecCP1Pos", new Vector3(128f, 0f, 0f));
            setOnce = kv.Bool("m_bSetOnce");
            transform = kv.TransformInput("m_transformInput", TransformInput.Cp0);
            kv.Ignore("m_nHeadLocation", "legacy field replaced by m_transformInput; VRF ignores it");
        }

        public override void Restart(ParticleSystem s) => s.ResetState(this);

        public override void Operate(ParticleSystem s, float strength)
        {
            var p = position.Eval(s);
            if (setOnce)
            {
                var done = s.State<Done>(this);
                if (done.Value) return;
                done.Value = true;
            }
            s.SetControlPointPosition(cp, Vector3.Transform(p, transform.Next(s)));
        }
    }

    // ---------------- Emitters ----------------

    /// <summary>VRF InstantaneousEmitter: one burst at the start time, or bursts per killed parent particle.</summary>
    sealed class InstantaneousEmitter : Emitter
    {
        readonly FloatInput count, startTime, parentParticleScale;
        readonly int maxPerFrame;
        readonly float initFromKilledParent;
        sealed class State { public int Remaining; public float EmitTime = -1f, TimeBase; public bool BurstComputed, EventBurstSettled, Stopped; }

        public InstantaneousEmitter(Kv kv) : base(kv)
        {
            count = kv.FloatInput("m_nParticlesToEmit", 100f);
            startTime = kv.FloatInput("m_flStartTime", 0f);
            parentParticleScale = kv.FloatInput("m_flParentParticleScale", -1f);
            maxPerFrame = kv.Int("m_nMaxEmittedPerFrame", -1);
            initFromKilledParent = kv.Float("m_flInitFromKilledParentParticles");
            // shortcut: snapshot emission (m_nSnapshotControlPoint) and m_nEventType other than killed are not ported; both stay in the field audit when set.
        }

        public override bool EmitsOnParentKill => initFromKilledParent > 0f;

        public override bool MayCreateMoreParticles(ParticleSystem s)
        {
            var st = s.State<State>(this);
            if (st.Stopped) return false;
            if (EmitsOnParentKill) return !st.EventBurstSettled || st.Remaining > 0;
            return !st.BurstComputed || st.Remaining > 0;
        }

        public override void StopEmission(ParticleSystem s) => s.State<State>(this).Stopped = true;

        // Created by ChatGPT/Codex: restarting a lightning child emits a new burst without deleting its old particles.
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
        sealed class State { public double Accumulator; public long Emitted; public float WindowStart = -1f, Duration, TimeBase; public bool Stopped, ForcePending; }

        public ContinuousEmitter(Kv kv, int behaviorVersion) : base(kv)
        {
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

        // Created by ChatGPT/Codex: finite emission windows restart at the current age; continuous streams keep their phase.
        public override void Restart(ParticleSystem s)
        {
            var st = Get(s);
            st.Stopped = false;
            st.ForcePending = false;
            st.Duration = duration.Eval(s);
            if (!IsFinite(st)) return;
            float timeBase = s.IsEndCapChild ? 0f : s.Age;
            st.WindowStart = timeBase + startTime.Eval(s); st.Accumulator = 0d; st.Emitted = 0; st.TimeBase = timeBase;
        }

        public override bool MayCreateMoreParticles(ParticleSystem s)
        {
            var st = Get(s);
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
            if (start > time) return;
            // A rate driven by the collection age is read at the age since the window started.
            float r = Math.Max(0f, strength * (rate.IsCollectionAge ? rate.AtAge(s.Age - start) : rate.Eval(s)));
            if (r <= 0f) return;

            double previous, current = time, span, budget;
            if (initFromKilledParent)
            {
                int events = s.EmitterEventCount;
                if (events == 0) return;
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
                if (r <= 0f || (st.Stopped && !st.ForcePending) || IsPastFadeOut(s)) return;
                if (st.Duration != 0f && time - step > start + st.Duration) return;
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

}
