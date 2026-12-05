using System;
using System.Collections.Generic;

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
            ["C_OP_RemapSpeedtoCP"] = (kv, v) => new RemapSpeedtoCP(kv),
            ["C_OP_SetControlPointOrientation"] = (kv, v) => new SetControlPointOrientation(kv),
            ["C_OP_DistanceBetweenCPsToCP"] = (kv, v) => new DistanceBetweenCPsToCP(kv),
            ["C_OP_SetRandomControlPointPosition"] = (kv, v) => new SetRandomControlPointPosition(kv),
            ["C_OP_PlayEndCapWhenFinished"] = (kv, v) => new PlayEndCapWhenFinished(kv),
            ["C_OP_SetCPOrientationToPointAtCP"] = (kv, v) => new SetCPOrientationToPointAtCP(kv),
            ["C_OP_SetControlPointPositions"] = (kv, v) => new SetControlPointPositions(kv),
            ["C_OP_SetParentControlPointsToChildCP"] = (kv, v) => new SetParentControlPointsToChildCP(kv),

            // Emitters
            ["C_OP_InstantaneousEmitter"] = (kv, v) => new InstantaneousEmitter(kv),
            ["C_OP_ContinuousEmitter"] = (kv, v) => new ContinuousEmitter(kv, v),
            ["C_OP_MaintainEmitter"] = (kv, v) => new MaintainEmitter(kv),
            ["C_OP_NoiseEmitter"] = (kv, v) => new NoiseEmitter(kv, v),

            // Initializers
            ["C_INIT_CreateOnModel"] = (kv, v) => new CreateOnModel(kv),
            ["C_INIT_CreateWithinSphereTransform"] = (kv, v) => new CreateWithinSphereTransform(kv),
            ["C_INIT_CreateWithinSphere"] = (kv, v) => new CreateWithinSphereTransform(kv, legacy: true),
            ["C_INIT_CreateSpiralSphere"] = (kv, v) => new CreateSpiralSphere(kv),
            ["C_INIT_CreateSequentialPath"] = (kv, v) => new CreateSequentialPath(kv),
            ["C_INIT_CreateSequentialPathV2"] = (kv, v) => new CreateSequentialPathV2(kv),
            ["C_INIT_CreateAlongPath"] = (kv, v) => new CreateAlongPath(kv),
            ["C_INIT_PointList"] = (kv, v) => new PointList(kv),
            ["C_INIT_PositionWarp"] = (kv, v) => new PositionWarp(kv),
            ["C_INIT_PositionOffset"] = (kv, v) => new PositionOffset(kv),
            ["C_INIT_InitFloat"] = (kv, v) => new InitFloat(kv),
            ["C_INIT_InitVec"] = (kv, v) => new InitVec(kv),
            ["C_INIT_RandomColor"] = (kv, v) => new RandomColor(kv),
            ["C_INIT_RandomYawFlip"] = (kv, v) => new RandomYawFlip(kv),
            ["C_INIT_RandomSequence"] = (kv, v) => new RandomSequence(kv),
            ["C_INIT_RandomSecondSequence"] = (kv, v) => new RandomSecondSequence(kv),
            ["C_INIT_RingWave"] = (kv, v) => new RingWave(kv),
            ["C_INIT_VelocityRandom"] = (kv, v) => new VelocityRandom(kv),
            ["C_INIT_InheritVelocity"] = (kv, v) => new InheritVelocity(kv),
            ["C_INIT_PositionPlaceOnGround"] = (kv, v) => new PositionPlaceOnGround(kv),
            ["C_INIT_InitialVelocityNoise"] = (kv, v) => new InitialVelocityNoise(kv),
            ["C_INIT_CreationNoise"] = (kv, v) => new CreationNoise(kv),
            ["C_INIT_AgeNoise"] = (kv, v) => new AgeNoise(kv),
            ["C_INIT_CreateInEpitrochoid"] = (kv, v) => new CreateInEpitrochoid(kv),
            ["C_INIT_RemapParticleCountToScalar"] = (kv, v) => new InitRemapParticleCountToScalar(kv),
            ["C_INIT_CreateFromParentParticles"] = (kv, v) => new CreateFromParentParticles(kv, v),
            ["C_INIT_InheritFromParentParticles"] = (kv, v) => new InheritParentInitializer(kv, v),
            ["C_INIT_InitFromParentKilled"] = (kv, v) => new InitFromParentKilled(kv),
            ["C_INIT_RadiusFromCPObject"] = (kv, v) => new RadiusFromCPObject(kv),
            ["C_INIT_InitialSequenceFromModel"] = (kv, v) => new InitialSequenceFromModel(kv),
            ["C_INIT_RandomNamedModelSequence"] = (kv, v) => new RandomNamedModelSequence(kv),
            ["C_INIT_RemapParticleCountToNamedModelSequenceScalar"] = (kv, v) => new RemapParticleCountToNamedModelSequenceScalar(kv),
            ["C_INIT_InitSkinnedPositionFromCPSnapshot"] = (kv, v) => new InitSkinnedPositionFromCPSnapshot(kv),
            ["C_INIT_RemapTransformOrientationToRotations"] = (kv, v) => new RemapTransformOrientationToRotations(kv),
            ["C_INIT_RemapInitialTransformDirectionToRotation"] = (kv, v) => new RemapInitialTransformDirectionToRotation(kv, v),
            ["C_INIT_RemapInitialDirectionToTransformToVector"] = (kv, v) => new RemapInitialDirectionToTransformToVector(kv),
            ["C_INIT_RemapTransformToVector"] = (kv, v) => new RemapTransformToVector(kv),
            ["C_INIT_RemapScalarToVector"] = (kv, v) => new RemapScalarToVector(kv),
            ["C_INIT_DistanceToCPInit"] = (kv, v) => new DistanceToCPInit(kv),
            ["C_INIT_Orient2DRelToCP"] = (kv, v) => new Orient2DRelToCP(kv),
            ["C_INIT_NormalAlignToCP"] = (kv, v) => new NormalAlignToCP(kv),

            // Operators
            ["C_OP_Decay"] = (kv, v) => new Decay(kv),
            ["C_OP_RadiusDecay"] = (kv, v) => new RadiusDecay(kv),
            ["C_OP_AlphaDecay"] = (kv, v) => new AlphaDecay(kv),
            ["C_OP_DistanceCull"] = (kv, v) => new DistanceCull(kv),
            ["C_OP_EndCapTimedDecay"] = (kv, v) => new EndCapTimedDecay(kv),
            ["C_OP_BasicMovement"] = (kv, v) => new BasicMovement(kv),
            ["C_OP_InterpolateRadius"] = (kv, v) => new InterpolateRadius(kv),
            ["C_OP_FadeInSimple"] = (kv, v) => new FadeInSimple(kv),
            ["C_OP_FadeOutSimple"] = (kv, v) => new FadeOutSimple(kv),
            ["C_OP_ColorInterpolate"] = (kv, v) => new ColorInterpolate(kv),
            ["C_OP_PositionLock"] = (kv, v) => new PositionLock(kv),
            ["C_OP_NormalLock"] = (kv, v) => new NormalLock(kv),
            ["C_OP_SetToCP"] = (kv, v) => new SetToCP(kv),
            ["C_OP_DampenToCP"] = (kv, v) => new DampenToCP(kv),
            ["C_OP_PinParticleToCP"] = (kv, v) => new PinParticleToCP(kv),
            ["C_OP_MovementPlaceOnGround"] = (kv, v) => new MovementPlaceOnGround(kv),
            ["C_OP_MovementRotateParticleAroundAxis"] = (kv, v) => new MovementRotateParticleAroundAxis(kv),
            ["C_OP_MaintainSequentialPath"] = (kv, v) => new MaintainSequentialPath(kv),
            ["C_OP_LockToSavedSequentialPath"] = (kv, v) => new LockToSavedSequentialPath(kv, false),
            ["C_OP_LockToSavedSequentialPathV2"] = (kv, v) => new LockToSavedSequentialPath(kv, true),
            ["C_OP_InheritFromParentParticles"] = (kv, v) => new InheritParentOperator(kv),
            ["C_OP_InheritFromParentParticlesV2"] = (kv, v) => new InheritParentOperatorV2(kv),
            ["C_OP_RestartAfterDuration"] = (kv, v) => new RestartAfterDuration(kv),
            ["C_OP_SpinUpdate"] = (kv, v) => new SpinUpdate(kv),
            ["C_OP_Spin"] = (kv, v) => new Spin(kv, Field.Roll),
            ["C_OP_SpinYaw"] = (kv, v) => new Spin(kv, Field.Yaw),
            ["C_OP_SetFloat"] = (kv, v) => new SetFloat(kv),
            ["C_OP_RampScalarLinearSimple"] = (kv, v) => new RampScalarLinearSimple(kv),
            ["C_OP_RampScalarLinear"] = (kv, v) => new RampScalarLinear(kv),
            ["C_OP_RampScalarSpline"] = (kv, v) => new RampScalarSpline(kv),
            ["C_OP_RampScalarSplineSimple"] = (kv, v) => new RampScalarSplineSimple(kv),
            ["C_OP_FadeOut"] = (kv, v) => new FadeOutRandom(kv),
            ["C_OP_FadeIn"] = (kv, v) => new FadeInRandom(kv),
            ["C_OP_FadeAndKill"] = (kv, v) => new FadeAndKill(kv),
            ["C_OP_RemapParticleCountToScalar"] = (kv, v) => new RemapParticleCountToScalar(kv),
            ["C_OP_VectorNoise"] = (kv, v) => new VectorNoise(kv),
            ["C_OP_MaxVelocity"] = (kv, v) => new MaxVelocity(kv),
            ["C_OP_SetVec"] = (kv, v) => new SetVec(kv),
            ["C_OP_SetVectorAttributeToVectorExpression"] = (kv, v) => new SetVectorAttributeToVectorExpression(kv),
            ["C_OP_OscillateScalarSimple"] = (kv, v) => new OscillateScalarSimple(kv),
            ["C_OP_OscillateScalar"] = (kv, v) => new OscillateScalar(kv),
            ["C_OP_OscillateVector"] = (kv, v) => new OscillateVector(kv),
            ["C_OP_RotateVector"] = (kv, v) => new RotateVector(kv),
            ["C_OP_LerpScalar"] = (kv, v) => new LerpScalar(kv),
            ["C_OP_LerpEndCapScalar"] = (kv, v) => new LerpEndCapScalar(kv),
            ["C_OP_ClampScalar"] = (kv, v) => new ClampScalar(kv),
            ["C_OP_CycleScalar"] = (kv, v) => new CycleScalar(kv),
            ["C_OP_RemapScalar"] = (kv, v) => new RemapScalar(kv),
            ["C_OP_RemapScalarOnceTimed"] = (kv, v) => new RemapScalarOnceTimed(kv),
            ["C_OP_RemapSpeed"] = (kv, v) => new RemapSpeed(kv),
            ["C_OP_DistanceBetweenTransforms"] = (kv, v) => new DistanceRemap(kv, true),
            ["C_OP_DistanceBetweenCPs"] = (kv, v) => new DistanceRemap(kv, true),
            ["C_OP_DistanceToTransform"] = (kv, v) => new DistanceRemap(kv, false),
            ["C_OP_PercentageBetweenTransforms"] = (kv, v) => new PercentageBetweenTransforms(kv),
            ["C_OP_PercentageBetweenCPs"] = (kv, v) => new PercentageBetweenTransforms(kv),
            ["C_OP_RemapCPtoScalar"] = (kv, v) => new RemapCPtoScalar(kv),
            ["C_OP_RemapCPtoVector"] = (kv, v) => new RemapCPtoVector(kv),
            ["C_OP_RemapDirectionToCPToVector"] = (kv, v) => new RemapDirectionToCPToVector(kv),
            ["C_OP_RemapVelocityToVector"] = (kv, v) => new RemapVelocityToVector(kv),
            ["C_OP_RemapTransformOrientationToYaw"] = (kv, v) => new RemapTransformOrientationToYaw(kv),
            ["C_OP_Orient2DRelToCP"] = (kv, v) => new Orient2DRelToCPOperator(kv),
            ["C_OP_RemapTransformVisibilityToScalar"] = (kv, v) => new RemapTransformVisibilityToScalar(kv),
            ["C_OP_SetChildControlPoints"] = (kv, v) => new SetChildControlPoints(kv),
            ["C_OP_SetPerChildControlPoint"] = (kv, v) => new SetPerChildControlPoint(kv),
            ["C_OP_SetControlPointsToParticle"] = (kv, v) => new SetControlPointsToParticle(kv),
            ["C_OP_SetControlPointsToModelParticles"] = (kv, v) => new SetControlPointsToModelParticles(kv),
            ["C_OP_LockToBone"] = (kv, v) => new LockToBone(kv),
            ["C_OP_MoveToHitbox"] = (kv, v) => new MoveToHitbox(kv),
            ["C_OP_MovementSkinnedPositionFromCPSnapshot"] = (kv, v) => new MovementSkinnedPositionFromCPSnapshot(kv),
            ["C_OP_SnapshotRigidSkinToBones"] = (kv, v) => new SnapshotRigidSkinToBones(kv),
            ["C_OP_ControlpointLight"] = (kv, v) => new ControlpointLight(kv),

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
            ["C_OP_RenderSound"] = (kv, v) => new RenderSound(kv),
            ["C_OP_RenderDeferredLight"] = (kv, v) => new RenderDeferredLight(kv),
            ["C_OP_RenderProjected"] = (kv, v) => new RenderProjected(kv),
        };

        /// <param name="behaviorVersion">The system's m_nBehaviorVersion, for classes whose parsing depends on it.</param>
        public static Function Create(string className, Kv kv, int behaviorVersion) =>
            className != null && registry.TryGetValue(className, out var make) ? make(kv, behaviorVersion) : null;

        public static bool IsSupported(string className) => className != null && registry.ContainsKey(className);

        internal static int TransformCp(Kv kv, string key = "m_TransformInput") => kv.Sub(key).Int("m_nControlPoint");
    }
}
