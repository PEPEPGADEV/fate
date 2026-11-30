using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using Fbt.Vfx;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    public sealed class VfxAuditFixTests
    {
        const float Dt = 1f / 30f;

        sealed class StubModel : IParticleModel
        {
            public ParticleModelGeometry Geometry { get; } = new ParticleModelGeometry();
            public IReadOnlyList<string> Sequences => Array.Empty<string>();
            public bool IsLooping(int sequence) => false;
            public float CycleFrames(int sequence) => 0f;
            public float CycleDuration(int sequence) => 0f;
            public bool CanAnimate => false;
            public bool IsTranslucent => false;
            public Vector3 BoundsCenter => (Geometry.BoundsMin + Geometry.BoundsMax) * 0.5f;
            public IReadOnlyList<string> MaterialGroups => Array.Empty<string>();
            public int MeshGroupCount => 1;
            public ulong DefaultMeshGroupMask => 1;
            public IReadOnlyList<int[]> BodyGroups => Array.Empty<int[]>();
            public bool TryAttachment(string name, int sequence, float time, out Matrix4x4 pose)
            {
                pose = Matrix4x4.Identity;
                return false;
            }
        }

        sealed class StubModelObject : IParticleModelObject
        {
            public IParticleModel Model { get; set; }
            public Matrix4x4 Transform { get; set; } = Matrix4x4.Identity;
            public Matrix4x4[] Pose;
            public float Scale => 1f;
            public int SequenceIndex => -1;
            public float SequenceRate => 1f;
            public void GetBonePose(Matrix4x4[] pose) => Array.Copy(Pose ?? Model.Geometry.BindPose, pose, pose.Length);
        }

        static StubModel MakeHitboxModel(Vector3 bonePos)
        {
            var m = new StubModel();
            m.Geometry.BindPose = new[] { Matrix4x4.CreateTranslation(bonePos) };
            m.Geometry.HitboxSets["default"] = new[] { new ModelHitbox(0, Vector3.Zero, Vector3.Zero) };
            return m;
        }

        static ParticleSystem Make(string body, Func<string, ParticleSystemDefinition> loader = null) =>
            new ParticleSystem(new ParticleSystemDefinition("audit_test", "{ " + body + " }", loader), 42);

        static void Bind(ParticleSystem s, StubModel model, StubModelObject obj, int cp = 0)
        {
            var c = ControlPoint.At(Vector3.Zero);
            c.Model = model;
            c.ModelObject = obj;
            s.SetControlPoint(cp, c);
        }

        [Test]
        public void CreateSpiralSphere_PreservesPriorPositionPrevious_SupportsOverrideCp_AndNegativeCpIdentity()
        {
            // Earlier initializer writes PositionPrevious (field 2); CreateSpiralSphere must not overwrite it.
            var keepPrev = Make(@"m_nBehaviorVersion = 12 m_nInitialParticles = 2 m_flConstantLifespan = 5
                m_Initializers = [
                    { _class = ""C_INIT_InitVec"" m_nOutputField = 2 m_InputValue = [ 99, 0, 0 ] }
                    { _class = ""C_INIT_CreateSpiralSphere"" m_flDensity = 4 m_flInitialRadius = 10 m_flInitialSpeedMin = 50 m_flInitialSpeedMax = 50 }
                ]");
            keepPrev.Step(Dt);
            Assert.IsEmpty(keepPrev.Definition.Unsupported);
            Assert.That(keepPrev.Particles.Vectors(Field.PositionPrevious)[0].X, Is.EqualTo(99f).Within(0.01f));

            // Legacy m_nOverrideCP scales radius by CP.X, density by CP.Y, speed by CP.Z; negative m_nControlPointNumber resolves to Identity.
            var ov = Make(@"m_nBehaviorVersion = 12 m_nInitialParticles = 4 m_flConstantLifespan = 5
                m_Initializers = [
                    { _class = ""C_INIT_CreateSpiralSphere"" m_nControlPointNumber = -1 m_nOverrideCP = 2
                      m_nDensity = 4 m_flInitialRadius = 10 m_flInitialSpeedMin = 20 m_flInitialSpeedMax = 20 }
                ]");
            ov.SetControlPointPosition(0, new Vector3(500f, 0f, 0f));
            ov.SetControlPointPosition(2, new Vector3(3f, 2f, 4f));
            ov.Step(Dt);
            Assert.IsEmpty(ov.Definition.Unsupported);
            // Negative CP means centered at origin (0,0,0), not CP0 (500,0,0); scaled radius = 10 * 3 = 30.
            var p0 = ov.Particles.Vectors(Field.Position)[0];
            var prev0 = ov.Particles.Vectors(Field.PositionPrevious)[0];
            Assert.That(p0.Length(), Is.EqualTo(30f).Within(0.05f));
            float speed0 = (p0 - prev0).Length() / 0.05f;
            Assert.That(speed0, Is.EqualTo(80f).Within(0.2f));
        }

        [Test]
        public void RemapScalarOnceTimed_DefaultsToNonProportionalSystemAge_AndRestartsCleanly()
        {
            var s = Make(@"m_nBehaviorVersion = 12 m_nMaxParticles = 4 m_flConstantLifespan = 10 m_flConstantRadius = 2 m_flMaximumTimeStep = 0.5
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 1 } ]
                m_Operators = [
                    { _class = ""C_OP_RemapScalarOnceTimed"" m_flRemapTime = 1.6 m_flInputMin = 0 m_flInputMax = 1 m_flOutputMin = 50 m_flOutputMax = 50 m_nFieldOutput = 3 }
                ]");
            // Step to 1.5s <= 1.6s -> must not trigger yet despite proportional default previously eating 1.6*10s.
            for (int i = 0; i < 3; i++) s.Step(0.5f);
            Assert.That(s.Particles.Floats(Field.Radius)[0], Is.EqualTo(2f).Within(0.01f));

            // Step past 1.6s -> triggers once.
            s.Step(0.5f);
            Assert.That(s.Particles.Floats(Field.Radius)[0], Is.EqualTo(50f).Within(0.01f));

            // Reset radius externally and step again -> must not re-trigger until Restart().
            s.Particles.Floats(Field.Radius)[0] = 7f;
            s.Step(0.5f);
            Assert.That(s.Particles.Floats(Field.Radius)[0], Is.EqualTo(7f).Within(0.01f));

            // After Restart() it can trigger again once s.Age > 1.6 (Wait: Restart keeps non-EndCap Age, so re-test on fresh Reset vs Restart after >1.6? Note RemapTime check is s.Age > remapTime).
            s.Restart();
            s.Step(0.5f);
            Assert.That(s.Particles.Floats(Field.Radius)[0], Is.EqualTo(50f).Within(0.01f));
        }

        [Test]
        public void RemapScalar_DefaultsInputToAlpha_AndReadsExplicitLifeDuration()
        {
            // Default input must be Field.Alpha (not LifeDuration / normalized age).
            var defAlpha = Make(@"m_nBehaviorVersion = 12 m_nMaxParticles = 2 m_flConstantLifespan = 10
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 1 } ]
                m_Initializers = [ { _class = ""C_INIT_InitFloat"" m_nOutputField = 7 m_InputValue = 0.25 } ]
                m_Operators = [ { _class = ""C_OP_RemapScalar"" m_flInputMin = 0 m_flInputMax = 1 m_flOutputMin = 0 m_flOutputMax = 100 m_nFieldOutput = 3 } ]");
            defAlpha.Step(Dt);
            Assert.IsEmpty(defAlpha.Definition.Unsupported);
            Assert.That(defAlpha.Particles.Floats(Field.Radius)[0], Is.EqualTo(25f).Within(0.1f));

            // Explicit Field.LifeDuration (1) must read LifeDuration, not substitute normalized age.
            var expLife = Make(@"m_nBehaviorVersion = 12 m_nMaxParticles = 2 m_flConstantLifespan = 4
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 1 } ]
                m_Operators = [ { _class = ""C_OP_RemapScalar"" m_nFieldInput = 1 m_flInputMin = 0 m_flInputMax = 8 m_flOutputMin = 0 m_flOutputMax = 80 m_nFieldOutput = 3 } ]");
            expLife.Step(Dt);
            Assert.That(expLife.Particles.Floats(Field.Radius)[0], Is.EqualTo(40f).Within(0.1f));
        }

        [Test]
        public void MoveToHitbox_UsesAbsoluteSeconds_AndUpdatesPositionPrevious()
        {
            var model = MakeHitboxModel(new Vector3(100f, 0f, 0f));
            var obj = new StubModelObject { Model = model };
            var s = Make(@"m_nBehaviorVersion = 12 m_nInitialParticles = 1 m_flConstantLifespan = 10 m_flMaximumTimeStep = 0.5
                m_Initializers = [
                    { _class = ""C_INIT_CreateOnModel"" }
                    { _class = ""C_INIT_InitVec"" m_nOutputField = 0 m_InputValue = [ 0, 0, 0 ] }
                    { _class = ""C_INIT_InitVec"" m_nOutputField = 2 m_InputValue = [ 0, 0, 0 ] }
                ]
                m_Operators = [
                    { _class = ""C_OP_MoveToHitbox"" m_flLifeTimeLerpStart = 0.175 m_flLifeTimeLerpEnd = 4.0 m_flPrevPosScale = 1 }
                ]");
            Bind(s, model, obj, 0);
            // Step to 3.9s (normalized age = 0.39 < 0.4, absolute age = 3.9s inside 0.175..4.0).
            for (int i = 0; i < 8; i++) s.Step(0.4875f);
            var pos = s.Particles.Vectors(Field.Position)[0];
            var prev = s.Particles.Vectors(Field.PositionPrevious)[0];
            Assert.That(pos.X, Is.GreaterThan(99f));
            Assert.That(prev.X, Is.EqualTo(pos.X).Within(0.05f));
        }

        [Test]
        public void RenderModels_IsolatesMaterialVarsAndDynamicInputModelsPerSystem()
        {
            var def = new ParticleSystemDefinition("models", @"{
                m_nBehaviorVersion = 12 m_nInitialParticles = 1 m_flConstantLifespan = 10 m_flConstantRadius = 2
                m_Initializers = [
                    { _class = ""C_INIT_InitFloat"" m_nOutputField = 3 m_InputValue = 5 }
                ]
                m_Renderers = [
                    { _class = ""C_OP_RenderModels""
                      m_modelInput = { m_nType = ""PM_TYPE_CONTROL_POINT"" m_nControlPoint = 0 }
                      m_MaterialVars = [ { m_strVariable = ""$val"" m_nVariableField = 3 } ] }
                ]
            }", null);
            Assert.IsEmpty(def.Unsupported);
            var renderer = (RenderModels)def.Renderers[0];
            var ctx = new RenderContext { Camera = new RenderView { Location = new Vector3(0, -100, 0), Forward = Vector3.UnitY, Right = Vector3.UnitX, Up = Vector3.UnitZ, ProjectionM22 = 1f, WindowSize = new Vector2(1280, 720) } };

            var m1 = MakeHitboxModel(Vector3.Zero);
            var m2 = MakeHitboxModel(Vector3.UnitX);
            var s1 = new ParticleSystem(def, 1);
            var s2 = new ParticleSystem(def, 2);
            Bind(s1, m1, new StubModelObject { Model = m1 }, 0);
            Bind(s2, m2, new StubModelObject { Model = m2 }, 0);
            s1.Step(Dt);
            s2.Step(Dt);
            s2.Particles.Floats(Field.Radius)[0] = 99f;

            var inst1 = new List<ModelInstance>();
            var inst2 = new List<ModelInstance>();
            var vars1 = new List<float>();
            var vars2 = new List<float>();
            renderer.Fill(s1, ctx, inst1, vars1);
            renderer.Fill(s2, ctx, inst2, vars2);

            Assert.That(inst1.Count, Is.EqualTo(1));
            Assert.That(inst2.Count, Is.EqualTo(1));
            Assert.That(inst1[0].Model, Is.SameAs(m1));
            Assert.That(inst2[0].Model, Is.SameAs(m2));
            Assert.That(vars1, Is.EqualTo(new[] { 5f }));
            Assert.That(vars2, Is.EqualTo(new[] { 99f }));

            // Reset removes dynamic CP input models instead of retaining them across pooled reuse.
            s1.Reset(99);
            s1.Step(Dt);
            renderer.Fill(s1, ctx, inst1, vars1);
            Assert.That(inst1.Count, Is.EqualTo(0));
        }

        [Test]
        public void ParticleSystem_SetControlPointModel_RaisesHighestControlPoint_AndClearControlPointModelsClearsIt()
        {
            var s = Make("m_nMaxParticles = 1");
            var m = MakeHitboxModel(Vector3.Zero);
            var obj = new StubModelObject { Model = m };
            s.SetControlPointModel(12, m, obj);
            Assert.That(s.HighestControlPoint, Is.GreaterThanOrEqualTo(12));
            Assert.That(s.ControlPoint(12).Model, Is.SameAs(m));
            s.ClearControlPointModels();
            Assert.That(s.ControlPoint(12).Model, Is.Null);
            Assert.That(s.ControlPoint(12).ModelObject, Is.Null);
        }

        [Test]
        public void ContinuousEmitter_Restart_ResumesEmissionAfterEndCap()
        {
            var s = Make(@"m_nBehaviorVersion = 12 m_nMaxParticles = 16 m_flConstantLifespan = 0.05
                m_Emitters = [ { _class = ""C_OP_ContinuousEmitter"" m_flEmitRate = 100 m_flEmissionDuration = 0.1 } ]
                m_Operators = [ { _class = ""C_OP_Decay"" } ]");
            s.Step(Dt);
            Assert.That(s.Particles.Count, Is.GreaterThan(0));
            s.EndCap();
            for (int i = 0; i < 4; i++) s.Step(Dt);
            Assert.That(s.Particles.Count, Is.EqualTo(0));
            s.Restart();
            s.Step(Dt);
            Assert.That(s.Particles.Count, Is.GreaterThan(0));
        }

        [Test]
        public void SpriteSheet_SheetCache_HandlesDegenerateFramesAndOutOfRangeUvSafely()
        {
            var sheet = SpriteSheet.Parse(
                "sequence 0 0 0.5\n" +
                "frame 0.5 0.0 0.0 0.5 0.5 0.0 0.0 0.0 0.0\n" +
                "frame 0.0 -0.25 0.0 1.5 0.5 0.0 0.0 1.0 1.0\n");
            var cache = new SheetCache();
            var (firstRow, seqCount) = cache.GetRows(sheet);
            Assert.That(seqCount, Is.EqualTo(1));
            Assert.That(firstRow, Is.EqualTo(0));
            Assert.That(cache.Texels.Length, Is.GreaterThan(0));
            // Window rect at (row=1, col=1): out-of-range [-0.25, 1.5] UVs must clamp to [0, 65535] without wraparound.
            int winIdx = (SheetCache.Columns + 1) * 4;
            Assert.That(cache.Texels[winIdx], Is.EqualTo((ushort)0));
            Assert.That(cache.Texels[winIdx + 2], Is.EqualTo(ushort.MaxValue));
        }

        [Test]
        public void VectorInput_FloatInterp_ZeroSpan_DoesNotProduceNaN()
        {
            var s = Make(@"m_nBehaviorVersion = 12 m_nInitialParticles = 1 m_flConstantLifespan = 5
                m_Initializers = [
                    { _class = ""C_INIT_InitVec"" m_nOutputField = 0
                      m_InputValue = { m_nType = ""PVEC_TYPE_FLOAT_INTERP_CLAMPED"" m_FloatInterp = 5
                        m_flInterpInput0 = 5 m_flInterpInput1 = 5
                        m_vInterpOutput0 = [ 2, 3, 4 ] m_vInterpOutput1 = [ 10, 20, 30 ] } }
                ]");
            s.Step(Dt);
            var p = s.Particles.Vectors(Field.Position)[0];
            Assert.That(float.IsFinite(p.X) && float.IsFinite(p.Y) && float.IsFinite(p.Z), Is.True);
        }

        [Test]
        public void MovementRotateParticleAroundAxis_UsesLegacyControlPointFallback()
        {
            var s = Make(@"m_nBehaviorVersion = 4 m_nInitialParticles = 1 m_flConstantLifespan = 5 m_flMaximumTimeStep = 0.5
                m_Initializers = [ { _class = ""C_INIT_InitVec"" m_nOutputField = 0 m_InputValue = [ 110, 0, 0 ] } ]
                m_Operators = [ { _class = ""C_OP_MovementRotateParticleAroundAxis"" m_nCP = 2 m_flRotRate = 90 } ]");
            s.SetControlPointPosition(2, new Vector3(100f, 0f, 0f));
            s.Step(0.5f);
            // Rotating (110,0,0) around CP2 (100,0,0) +Z by 45 degrees stays radius 10 from (100,0,0), not radius 110 from origin.
            var p = s.Particles.Vectors(Field.Position)[0];
            Assert.That(Vector3.Distance(p, new Vector3(100f, 0f, 0f)), Is.EqualTo(10f).Within(0.05f));
        }

        [Test]
        public void ModelHitboxCache_InvalidatesOnRestart_WhenEndCapChildReplaysSameAge()
        {
            var model = MakeHitboxModel(new Vector3(10f, 0f, 0f));
            var obj = new StubModelObject { Model = model };
            ParticleSystemDefinition Loader(string name)
            {
                if (name != "endcap_child") return null;
                return new ParticleSystemDefinition("endcap_child", @"{
                    m_nBehaviorVersion = 12 m_nMaxParticles = 8 m_flConstantLifespan = 5
                    m_Emitters = [ { _class = ""C_OP_ContinuousEmitter"" m_flEmitRate = 20 m_flEmissionDuration = 0.5 } ]
                    m_Initializers = [ { _class = ""C_INIT_CreateOnModel"" } ]
                    m_Operators = [ { _class = ""C_OP_MoveToHitbox"" m_nLerpType = ""HITBOX_LERP_CONSTANT"" m_flInterpolation = 1 } ]
                }", null);
            }

            var parent = Make(@"m_nBehaviorVersion = 12 m_nMaxParticles = 1 m_flConstantLifespan = 5
                m_Children = [ { m_ChildRef = ""endcap_child"" m_bEndCap = true } ]", Loader);
            Bind(parent, model, obj, 0);

            parent.EndCap();
            parent.Step(0.1f);
            var child = parent.Children[0];
            Assert.That(child.Particles.Count, Is.GreaterThan(0));
            Assert.That(child.Particles.Vectors(Field.Position)[0].X, Is.EqualTo(10f).Within(0.05f));

            // Move bone pose, Restart, and replay the exact same age (0.1s) on the EndCapChild.
            obj.Pose = new[] { Matrix4x4.CreateTranslation(50f, 0f, 0f) };
            parent.Restart();
            parent.EndCap();
            parent.Step(0.1f);
            Assert.That(child.Particles.Vectors(Field.Position)[child.Particles.Count - 1].X, Is.EqualTo(50f).Within(0.05f));
            parent.Step(0.1f);
            Assert.That(child.Particles.Vectors(Field.Position)[0].X, Is.EqualTo(50f).Within(0.05f));
        }

        [Test]
        public void PositionPlaceOnGround_UsesGroundHeight_AndComputesSlopeNormal()
        {
            // Elevated flat Fuyuki terrain: particle at Z=384 with offset=12 must land at 396, not -128..+268.
            var flat = Make(@"m_nBehaviorVersion = 12 m_nInitialParticles = 1 m_flConstantLifespan = 5
                m_Initializers = [
                    { _class = ""C_INIT_CreateWithinSphereTransform"" }
                    { _class = ""C_INIT_PositionPlaceOnGround"" m_flOffset = 12 }
                ]");
            flat.SetGroundHeight((_, _) => 384f);
            flat.SetControlPointPosition(0, new Vector3(0f, 0f, 384f));
            flat.Step(Dt);
            Assert.That(flat.Particles.Vectors(Field.Position)[0].Z, Is.EqualTo(396f).Within(0.05f));

            // Sloped terrain: places particle on ground height and computes surface normal from gradient.
            var slope = Make(@"m_nBehaviorVersion = 12 m_nInitialParticles = 1 m_flConstantLifespan = 5
                m_Initializers = [
                    { _class = ""C_INIT_CreateWithinSphereTransform"" }
                    { _class = ""C_INIT_PositionPlaceOnGround"" m_bSetNormal = true }
                ]");
            slope.SetGroundHeight((x, _) => 128f + 0.5f * x);
            slope.SetControlPointPosition(0, new Vector3(0f, 0f, 148f));
            slope.Step(Dt);
            Assert.That(slope.Particles.Vectors(Field.Position)[0].Z, Is.EqualTo(128f).Within(0.05f));
            var expectedNormal = Vector3.Normalize(new Vector3(-0.5f, 0f, 1f));
            Assert.That(Vector3.Distance(slope.Particles.Vectors(Field.Normal)[0], expectedNormal), Is.LessThan(0.002f));
        }

        [Test]
        public void WorldTraceConstraint_UsesGroundHeightNormal_OnSlope()
        {
            var s = Make(@"m_nBehaviorVersion = 12 m_nInitialParticles = 1 m_flConstantLifespan = 5 m_flConstantRadius = 0
                m_Initializers = [ { _class = ""C_INIT_CreateWithinSphereTransform"" } ]
                m_Operators = [ { _class = ""C_OP_BasicMovement"" m_Gravity = [ 0, 0, -2000 ] } ]
                m_Constraints = [ { _class = ""C_OP_WorldTraceConstraint"" m_flBounceAmount = 1 m_bSetNormal = true } ]");
            s.SetGroundHeight((x, _) => 128f + 0.5f * x);
            s.SetControlPointPosition(0, new Vector3(0f, 0f, 130f));
            for (int i = 0; i < 6; i++) s.Step(Dt);

            // Falling straight down onto z = 128 + 0.5*x reflects downhill (-X), not straight back up.
            var expectedNormal = Vector3.Normalize(new Vector3(-0.5f, 0f, 1f));
            Assert.That(Vector3.Distance(s.Particles.Vectors(Field.Normal)[0], expectedNormal), Is.LessThan(0.002f));
            var velocity = s.Particles.Vectors(Field.Position)[0] - s.Particles.Vectors(Field.PositionPrevious)[0];
            Assert.That(velocity.X, Is.LessThan(-0.05f));
        }

        [Test]
        public void DistanceBetweenCPsToCP_LosTrace_UsesGroundHeight()
        {
            var s = Make(@"m_nBehaviorVersion = 12 m_nMaxParticles = 1 m_flConstantLifespan = 5
                m_PreEmissionOperators = [
                    { _class = ""C_OP_DistanceBetweenCPsToCP"" m_bLOS = true m_flLOSScale = 1 m_flInputMax = 100 m_flOutputMax = 100 }
                ]");
            s.SetGroundHeight((_, _) => 200f);
            s.SetControlPointPosition(0, new Vector3(0f, 0f, 250f));
            s.SetControlPointPosition(1, new Vector3(0f, 0f, 150f));
            s.Step(Dt);
            Assert.That(s.ControlPoint(2).Position.X, Is.EqualTo(50f).Within(0.05f));
        }

        [Test]
        public void PositionPlaceOnGround_LiftsParticleSlightlyBelowSlope_OntoGroundHeight()
        {
            var lifted = Make(@"m_nBehaviorVersion = 12 m_nInitialParticles = 1 m_flConstantLifespan = 5
                m_Initializers = [
                    { _class = ""C_INIT_CreateWithinSphereTransform"" }
                    { _class = ""C_INIT_PositionPlaceOnGround"" m_flOffset = 12 }
                ]");
            lifted.SetGroundHeight((_, _) => 215f);
            lifted.SetControlPointPosition(0, new Vector3(0f, 0f, 200f));
            lifted.Step(Dt);
            Assert.That(lifted.Particles.Vectors(Field.Position)[0].Z, Is.EqualTo(227f).Within(0.05f));

            // Deeper than max trace length (128) still misses rather than snapping across cliffs.
            var deepMiss = Make(@"m_nBehaviorVersion = 12 m_nInitialParticles = 1 m_flConstantLifespan = 5
                m_Initializers = [
                    { _class = ""C_INIT_CreateWithinSphereTransform"" }
                    { _class = ""C_INIT_PositionPlaceOnGround"" m_flOffset = 12 m_nTraceMissBehavior = ""PARTICLE_TRACE_MISS_BEHAVIOR_KILL"" }
                ]");
            deepMiss.SetGroundHeight((_, _) => 215f);
            deepMiss.SetControlPointPosition(0, new Vector3(0f, 0f, 50f));
            deepMiss.Step(Dt);
            Assert.That(deepMiss.Particles.Floats(Field.LifeDuration)[0], Is.LessThan(0f));
        }

        [Test]
        public void RenderTrails_PreallocatesStateOnMainThreadAndEvaluatesInputsInStep()
        {
            var sys = Make(@"m_nInitialParticles = 2 m_flConstantRadius = 8
                m_Renderers = [ { _class = ""C_OP_RenderTrails"" m_flMaxLength = 120 m_flMinLength = 10 } ]");
            sys.Particles.Vectors(Field.Position)[0] = new Vector3(50f, 0f, 0f);
            sys.Step(Dt);

            var renderer = sys.Definition.Renderers.OfType<RenderTrails>().Single();
            var ctx = new RenderContext
            {
                Camera = new RenderView
                {
                    Location = new Vector3(0f, 0f, 500f),
                    Forward = -Vector3.UnitZ,
                    Right = Vector3.UnitX,
                    Up = Vector3.UnitY,
                    ProjectionM22 = 1.5f,
                    WindowSize = new Vector2(1280f, 720f),
                }
            };
            var trails = new List<TrailInstance>();
            renderer.FillAppend(sys, ctx, trails);
            Assert.AreEqual(2, trails.Count, "Pre-allocated RenderTrails state must emit trails safely on worker FillAppend.");

            var emptyDynamic = Make(@"m_nMaxParticles = 8
                m_Renderers = [ { _class = ""C_OP_RenderTrails""
                    m_vecHeadColorScale = { m_nType = ""PVEC_TYPE_FLOAT_COMPONENTS""
                        m_FloatComponentX = { m_nType = ""PF_TYPE_RANDOM_UNIFORM"" m_flRandomMin = 0.2 m_flRandomMax = 0.8 }
                        m_FloatComponentY = { m_nType = ""PF_TYPE_LITERAL"" m_flLiteralValue = 1 }
                        m_FloatComponentZ = { m_nType = ""PF_TYPE_LITERAL"" m_flLiteralValue = 1 } } } ]");
            var emptyRenderer = emptyDynamic.Definition.Renderers.OfType<RenderTrails>().Single();
            long callStampBefore = emptyDynamic.CallStamp;
            trails.Clear();
            emptyRenderer.FillAppend(emptyDynamic, ctx, trails);
            Assert.AreEqual(0, trails.Count);
            Assert.AreEqual(callStampBefore, emptyDynamic.CallStamp, "0-particle RenderTrails FillAppend must return immediately without evaluating inputs on workers.");
        }

        [Test]
        public void ControlPointClamps_AndScaleControlPointDefaults_PreventOutOfRangeAndZeroScale()
        {
            var sys = Make(@"m_nInitialParticles = 4
                m_Emitters = [ { _class = ""C_OP_NoiseEmitter"" m_nScaleControlPoint = 11 } ]
                m_Operators = [
                    { _class = ""C_OP_SetControlPointsToParticle"" m_nFirstControlPoint = 60 m_nNumControlPoints = 10 }
                    { _class = ""C_OP_CycleScalar"" m_nCPScale = 120 m_flCycleTime = 1.0 }
                ]
                m_Renderers = [ { _class = ""C_OP_RenderModels"" m_nModelScaleCP = 9 } ]");

            Assert.AreEqual(Vector3.One, sys.ControlPoint(9).Position, "RenderModels scale CP must default to (1,1,1).");
            Assert.AreEqual(Vector3.One, sys.ControlPoint(11).Position, "NoiseEmitter scale CP must default to (1,1,1).");
            Assert.DoesNotThrow(() => sys.Step(Dt), "Out-of-range CP indices in SetControlPointsToParticle and CycleScalar must clamp to <= 63.");
        }

        sealed class NamedSeqModel : IParticleModel
        {
            public ParticleModelGeometry Geometry { get; } = new ParticleModelGeometry();
            public IReadOnlyList<string> Sequences { get; set; } = Array.Empty<string>();
            public bool IsLooping(int sequence) => false;
            public float CycleFrames(int sequence) => 0f;
            public float CycleDuration(int sequence) => 0f;
            public bool CanAnimate => false;
            public bool IsTranslucent => false;
            public Vector3 BoundsCenter => Vector3.Zero;
            public IReadOnlyList<string> MaterialGroups => Array.Empty<string>();
            public int MeshGroupCount => 1;
            public ulong DefaultMeshGroupMask => 1;
            public IReadOnlyList<int[]> BodyGroups => Array.Empty<int[]>();
            public bool TryAttachment(string name, int sequence, float time, out Matrix4x4 pose) { pose = Matrix4x4.Identity; return false; }
        }

        [Test]
        public void NamedModelSequences_RespectAuthoredNamesLinearOrderAndInitialRangeScale()
        {
            var linear = Make(@"m_flConstantLifespan = 10
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 3 } ]
                m_Initializers = [
                    { _class = ""C_INIT_RandomNamedModelSequence"" m_nControlPointNumber = 0 m_names = [ ""seq_b"", ""seq_d"", ""seq_a"" ] m_bLinear = true }
                    { _class = ""C_INIT_RemapParticleCountToNamedModelSequenceScalar"" m_nControlPointNumber = 0 m_nInputMin = 0 m_nInputMax = 2
                      m_outputMinName = ""seq_c"" m_outputMaxName = ""seq_e"" m_nFieldOutput = 18 }
                ]");
            var cp0 = ControlPoint.At(Vector3.Zero);
            cp0.Model = new NamedSeqModel { Sequences = new[] { "seq_a", "seq_b", "seq_c", "seq_d", "seq_e" } };
            linear.SetControlPoint(0, cp0);
            linear.Step(Dt);

            var seq = linear.Particles.Floats(Field.SequenceNumber);
            Assert.AreEqual(1f, seq[0], 1e-4f, "seq_b -> index 1");
            Assert.AreEqual(3f, seq[1], 1e-4f, "seq_d -> index 3");
            Assert.AreEqual(0f, seq[2], 1e-4f, "seq_a -> index 0");

            var seq2 = linear.Particles.Floats(Field.ScratchFloat);
            Assert.AreEqual(2f, seq2[0], 1e-4f, "Particle 0 remaps to outputMinName ('seq_c' = 2)");
            Assert.AreEqual(3f, seq2[1], 1e-4f, "Particle 1 remaps halfway to 3");
            Assert.AreEqual(4f, seq2[2], 1e-4f, "Particle 2 remaps to outputMaxName ('seq_e' = 4)");
        }
    }
}
