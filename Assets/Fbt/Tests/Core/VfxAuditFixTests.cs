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

        static ParticleSystemDefinition LoadRealVfx(string path)
        {
            string file = "Assets/Art/Vfx/Resources/vfx/" + path + ".txt";
            return File.Exists(file) ? new ParticleSystemDefinition(path, File.ReadAllText(file), LoadRealVfx) : null;
        }

        static float Median5(float a, float b, float c, float d, float e)
        {
            static void Order(ref float x, ref float y) { if (x > y) (x, y) = (y, x); }
            Order(ref a, ref b); Order(ref d, ref e);
            Order(ref a, ref c); Order(ref b, ref c);
            Order(ref a, ref d); Order(ref c, ref d);
            Order(ref b, ref e); Order(ref b, ref c);
            return c;
        }

        static float SampleGroundH(Func<float, float, float> ground, Vector2 simPos, Vector2 dir)
        {
            var d = dir.LengthSquared() > 1e-6f ? Vector2.Normalize(dir) : Vector2.UnitX;
            const float step = 48f;
            float G(float offset) { var p = simPos + d * offset; return ground(p.X, p.Y); }
            return Median5(G(-2f * step), G(-step), G(0f), G(step), G(2f * step));
        }

        [Test]
        public void IkkiEProjectile_FollowsStairsElevation_WhenCp1UsesGroundHeightLookAhead()
        {
            static float StairHeight(float x, float _) =>
                x <= 100f ? 128f : x >= 500f ? 328f : 128f + 0.5f * (x - 100f);

            var def = LoadRealVfx("particles/main/heroes/ikki/ikki_e/ikki_e_main.vpcf");
            Assert.IsNotNull(def);
            Assert.IsEmpty(def.Unsupported);
            var sys = new ParticleSystem(def, 42);
            sys.SetGroundHeight(StairHeight);
            sys.SetControlPointPosition(0, new Vector3(0f, 0f, StairHeight(0f, 0f)));

            const float dt = 1f / 60f;
            const float speed = 1200f;
            float lookAheadUnits = Math.Clamp(speed * 0.08f, 64f, 160f);
            for (int tick = 0; tick < 30; tick++)
            {
                var simPos = new Vector2((tick + 1) * speed * dt, 0f);
                float gNow = SampleGroundH(StairHeight, simPos, Vector2.UnitX);
                var targetSim = simPos + Vector2.UnitX * lookAheadUnits;
                float gTarget = SampleGroundH(StairHeight, targetSim, Vector2.UnitX);
                float dz = gTarget - gNow;
                float slopeScale = Math.Clamp(MathF.Sqrt(1f + (dz / lookAheadUnits) * (dz / lookAheadUnits)), 1f, 1.35f);
                sys.SetControlPointPosition(1, new Vector3(targetSim.X, targetSim.Y, gTarget));
                sys.SetControlPointPosition(2, new Vector3(speed * slopeScale, 0f, 0f));
                sys.Step(dt);

                var particlePos = sys.Particles.Vectors(Field.Position)[0];
                Assert.That(Math.Abs(particlePos.Z - StairHeight(particlePos.X, particlePos.Y)), Is.LessThan(25f));
            }

            var endPos = sys.Particles.Vectors(Field.Position)[0];
            Assert.That(endPos.X, Is.GreaterThan(500f));
            Assert.That(endPos.Z, Is.EqualTo(328f).Within(15f));
        }

        [TestCase(1f / 60f, 0f, 45)]
        [TestCase(0.0035f * 0.1f, 0.3f, 200)]
        public void KiritsuguBullet_NeverReversesOrFlipsGlowTrail_AtNormalAndSlowTimeScale(float dt, float slope, int steps)
        {
            var def = LoadRealVfx("particles/main/masters/kiritsugu/kiritsugu_f/kiritsugu_bullet.vpcf");
            Assert.IsNotNull(def);
            var sys = new ParticleSystem(def, 42);
            const float speed = KiritsuguShot.BulletSpeed;
            const float heightOffset = 160f;
            var dir2 = Vector2.Normalize(new Vector2(0.8f, 0.6f));
            var dirHoriz = new Vector3(dir2.X, dir2.Y, 0f);
            float GroundAt(float x, float y) => 128f + slope * x;
            float lookAheadUnits = Math.Clamp(speed * 0.08f, 64f, 160f);

            sys.SetControlPointPosition(0, new Vector3(0f, 0f, GroundAt(0f, 0f) + heightOffset));
            sys.SetControlPointDirection(0, dirHoriz);

            for (int step = 0; step < steps; step++)
            {
                var simXy = dir2 * ((step + 1) * speed * dt);
                float gNow = SampleGroundH(GroundAt, simXy, dir2);
                var pNow = new Vector3(simXy.X, simXy.Y, gNow + heightOffset);
                var targetSim = simXy + dir2 * lookAheadUnits;
                float gTarget = SampleGroundH(GroundAt, targetSim, dir2);
                float dz = gTarget - gNow;
                float slopeScale = Math.Clamp(MathF.Sqrt(1f + (dz / lookAheadUnits) * (dz / lookAheadUnits)), 1f, 3f);

                sys.SetControlPointPosition(3, pNow);
                sys.SetControlPointDirection(3, dirHoriz);
                sys.SetControlPointPosition(1, new Vector3(targetSim.X, targetSim.Y, gTarget + heightOffset));
                sys.SetControlPointDirection(1, dirHoriz);
                sys.SetControlPointPosition(2, new Vector3(speed * slopeScale, 0f, 0f));
                sys.Step(dt);

                Assert.AreEqual(1, sys.Particles.Count);
                var bulletPos = sys.Particles.Vectors(Field.Position)[0];
                var bulletPrev = sys.Particles.Vectors(Field.PositionPrevious)[0];
                var bulletMove = bulletPos - bulletPrev;
                var expectedDir = Vector3.Normalize(new Vector3(dir2.X, dir2.Y, slope * dir2.X));
                if (bulletMove.LengthSquared() > 1e-6f)
                    Assert.That(Vector3.Dot(Vector3.Normalize(bulletMove), expectedDir), Is.GreaterThan(0.95f),
                        $"Bullet reversed at step {step}");
                Assert.That(Vector3.Distance(bulletPos, pNow), Is.LessThan(40f),
                    $"Bullet drifted from simPos at step {step}");

                var glow = sys.Children[0];
                Assert.AreEqual(1, glow.Particles.Count);
                var glowPos = glow.Particles.Vectors(Field.Position)[0];
                var glowPrev = glow.Particles.Vectors(Field.PositionPrevious)[0];
                var glowMove = glowPos - glowPrev;
                if (glowMove.LengthSquared() > 1e-6f)
                    Assert.That(Vector3.Dot(Vector3.Normalize(glowMove), expectedDir), Is.GreaterThan(0.95f),
                        $"Glow trail flipped at step {step}");
            }
        }

        [Test]
        public void KiritsuguBullet_StaysSmoothOverHeightmapCracksAndCurbs()
        {
            var def = LoadRealVfx("particles/main/masters/kiritsugu/kiritsugu_f/kiritsugu_bullet.vpcf");
            Assert.IsNotNull(def);
            var sys = new ParticleSystem(def, 42);
            const float speed = KiritsuguShot.BulletSpeed;
            const float heightOffset = 160f;
            const float dt = 1f / 60f;
            float lookAheadUnits = Math.Clamp(speed * 0.08f, 64f, 160f);

            // Real Fuyuki road seam crack (128 -> 47 -> 80 -> 128 across 64u) plus a 20u sidewalk curb at x >= 600.
            static float StreetWithCracksAndCurb(float x, float _)
            {
                if (x >= 240f && x < 272f) return 47f;
                if (x >= 272f && x < 304f) return 80f;
                return x >= 600f ? 148f : 128f;
            }

            sys.SetControlPointPosition(0, new Vector3(0f, 0f, StreetWithCracksAndCurb(0f, 0f) + heightOffset));
            sys.SetControlPointDirection(0, Vector3.UnitX);

            float maxCrackPitchDeg = 0f;
            float maxPitchDeg = 0f;
            for (int tick = 0; tick < 50; tick++)
            {
                var simXy = new Vector2((tick + 1) * speed * dt, 0f);
                float gNow = SampleGroundH(StreetWithCracksAndCurb, simXy, Vector2.UnitX);
                var pNow = new Vector3(simXy.X, 0f, gNow + heightOffset);
                var targetSim = simXy + Vector2.UnitX * lookAheadUnits;
                float gTarget = SampleGroundH(StreetWithCracksAndCurb, targetSim, Vector2.UnitX);
                float dz = gTarget - gNow;
                float slopeScale = Math.Clamp(MathF.Sqrt(1f + (dz / lookAheadUnits) * (dz / lookAheadUnits)), 1f, 3f);

                sys.SetControlPointPosition(3, pNow);
                sys.SetControlPointDirection(3, Vector3.UnitX);
                sys.SetControlPointPosition(1, new Vector3(targetSim.X, targetSim.Y, gTarget + heightOffset));
                sys.SetControlPointDirection(1, Vector3.UnitX);
                sys.SetControlPointPosition(2, new Vector3(speed * slopeScale, 0f, 0f));
                sys.Step(dt);

                var bulletPos = sys.Particles.Vectors(Field.Position)[0];
                var bulletPrev = sys.Particles.Vectors(Field.PositionPrevious)[0];
                var mv = bulletPos - bulletPrev;
                float horiz = MathF.Sqrt(mv.X * mv.X + mv.Y * mv.Y);
                if (horiz > 1e-4f)
                {
                    float pitchDeg = MathF.Atan2(MathF.Abs(mv.Z), horiz) * (180f / MathF.PI);
                    if (simXy.X < 450f && pitchDeg > maxCrackPitchDeg) maxCrackPitchDeg = pitchDeg;
                    if (pitchDeg > maxPitchDeg) maxPitchDeg = pitchDeg;
                }
                Assert.That(bulletPos.Z, Is.InRange(128f + heightOffset - 2f, 148f + heightOffset + 2f),
                    $"Bullet dipped/spiked into crack at tick {tick}");

                var glow = sys.Children[0];
                var glowMove = glow.Particles.Vectors(Field.Position)[0] - glow.Particles.Vectors(Field.PositionPrevious)[0];
                if (glowMove.LengthSquared() > 1e-6f)
                    Assert.That(Vector3.Dot(Vector3.Normalize(glowMove), Vector3.UnitX), Is.GreaterThan(0.95f),
                        $"Glow reversed at tick {tick}");
            }
            Assert.That(maxCrackPitchDeg, Is.LessThan(1f));
            Assert.That(maxPitchDeg, Is.LessThan(15f));
        }

        [Test]
        public void ElevatedProjectiles_ClimbUphillStairsAndCliffsWithoutGoingUnderground()
        {
            static float RyuudouStairs(float x, float _) =>
                x <= 150f ? 256f : x >= 1150f ? 768f : 256f + (x - 150f) * 0.512f;
            static float SheerCliff(float x, float _) => x < 250f ? 256f : 512f;

            string[] vpcfs =
            {
                "particles/main/masters/kiritsugu/kiritsugu_f/kiritsugu_bullet.vpcf",
                "particles/main/masters/rin/rin_f/rin_projectile.vpcf",
            };
            float[] speeds = { KiritsuguShot.BulletSpeed, RinBarrage.BarrageSpeed };
            const float heightOffset = 160f;
            const float dt = 1f / 60f;

            void RunCase(string vpcf, float speed, Func<float, float, float> ground, int ticks, float expectedTopGround)
            {
                var def = LoadRealVfx(vpcf);
                Assert.IsNotNull(def, vpcf);
                var sys = new ParticleSystem(def, 42);
                float lookAheadUnits = Math.Clamp(speed * 0.08f, 64f, 160f);

                sys.SetControlPointPosition(0, new Vector3(0f, 0f, ground(0f, 0f) + heightOffset));
                sys.SetControlPointDirection(0, Vector3.UnitX);

                float endZ = 0f;
                for (int tick = 0; tick < ticks; tick++)
                {
                    var simXy = new Vector2((tick + 1) * speed * dt, 0f);
                    float gNow = SampleGroundH(ground, simXy, Vector2.UnitX);
                    var pNow = new Vector3(simXy.X, 0f, gNow + heightOffset);
                    var targetSim = simXy + Vector2.UnitX * lookAheadUnits;
                    float gTarget = SampleGroundH(ground, targetSim, Vector2.UnitX);
                    float dz = gTarget - gNow;
                    float slopeScale = Math.Clamp(MathF.Sqrt(1f + (dz / lookAheadUnits) * (dz / lookAheadUnits)), 1f, 3f);

                    sys.SetControlPointPosition(3, pNow);
                    sys.SetControlPointDirection(3, Vector3.UnitX);
                    sys.SetControlPointPosition(1, new Vector3(targetSim.X, targetSim.Y, gTarget + heightOffset));
                    sys.SetControlPointDirection(1, Vector3.UnitX);
                    sys.SetControlPointPosition(2, new Vector3(speed * slopeScale, 0f, 0f));
                    sys.Step(dt);

                    Assert.AreEqual(1, sys.Particles.Count);
                    var pos = sys.Particles.Vectors(Field.Position)[0];
                    var prev = sys.Particles.Vectors(Field.PositionPrevious)[0];
                    float localGround = ground(pos.X, pos.Y);
                    Assert.Greater(pos.Z, localGround + 40f, $"{vpcf} buried underground at tick {tick}: z={pos.Z}, ground={localGround}");
                    var mv = pos - prev;
                    if (mv.LengthSquared() > 1e-6f)
                        Assert.Greater(mv.X, 0f, $"{vpcf} reversed horizontally at tick {tick}");
                    endZ = pos.Z;
                }

                Assert.GreaterOrEqual(endZ, expectedTopGround + heightOffset - 30f, $"{vpcf} did not climb to plateau height.");
            }

            for (int i = 0; i < vpcfs.Length; i++)
            {
                RunCase(vpcfs[i], speeds[i], RyuudouStairs, 65, 768f);
                RunCase(vpcfs[i], speeds[i], SheerCliff, 35, 512f);
            }
        }

        [Test]
        public void RinProjectileTrail_TiltsAlong3DUphillSlope()
        {
            const float slope = 0.512f;
            float Ground(float x, float _) => 256f + slope * x;

            var def = LoadRealVfx("particles/main/masters/rin/rin_f/rin_projectile.vpcf");
            Assert.IsNotNull(def);
            Assert.IsEmpty(def.Unsupported);
            var sys = new ParticleSystem(def, 42);
            foreach (var child in sys.Children)
                Assert.IsEmpty(child.Definition.Unsupported, child.Definition.Path);

            const float speed = RinBarrage.BarrageSpeed;
            const float heightOffset = 160f;
            const float dt = 1f / 60f;
            float lookAheadUnits = Math.Clamp(speed * 0.08f, 64f, 160f);

            sys.SetControlPointPosition(0, new Vector3(0f, 0f, Ground(0f, 0f) + heightOffset));
            sys.SetControlPointDirection(0, Vector3.UnitX);

            for (int tick = 0; tick < 20; tick++)
            {
                var simXy = new Vector2((tick + 1) * speed * dt, 0f);
                float gNow = SampleGroundH(Ground, simXy, Vector2.UnitX);
                var pNow = new Vector3(simXy.X, 0f, gNow + heightOffset);
                var targetSim = simXy + Vector2.UnitX * lookAheadUnits;
                float gTarget = SampleGroundH(Ground, targetSim, Vector2.UnitX);
                float dz = gTarget - gNow;
                float slopeScale = Math.Clamp(MathF.Sqrt(1f + (dz / lookAheadUnits) * (dz / lookAheadUnits)), 1f, 3f);

                sys.SetControlPointPosition(3, pNow);
                sys.SetControlPointDirection(3, Vector3.UnitX);
                sys.SetControlPointPosition(1, new Vector3(targetSim.X, targetSim.Y, gTarget + heightOffset));
                sys.SetControlPointDirection(1, Vector3.UnitX);
                sys.SetControlPointPosition(2, new Vector3(speed * slopeScale, 0f, 0f));
                sys.Step(dt);
            }

            var ctx = new RenderContext
            {
                Camera = new RenderView
                {
                    Location = new Vector3(300f, -600f, 800f),
                    Forward = Vector3.Normalize(new Vector3(0f, 0.8f, -0.6f)),
                    Right = Vector3.UnitX,
                    Up = Vector3.Normalize(new Vector3(0f, 0.6f, 0.8f)),
                    ProjectionM22 = 1.5f,
                    WindowSize = new Vector2(1280f, 720f),
                }
            };

            var selfChild = sys.Children.FirstOrDefault(c => c.Definition.Path.EndsWith("rin_projectile_self.vpcf", StringComparison.Ordinal));
            Assert.IsNotNull(selfChild, "Missing child rin_projectile_self.vpcf");
            var spriteRenderer = selfChild.Definition.Renderers.OfType<RenderSprites>().FirstOrDefault();
            Assert.IsNotNull(spriteRenderer, "Expected RenderSprites in rin_projectile_self.vpcf");
            var cards = new List<CardInstance>();
            spriteRenderer.Fill(selfChild, ctx, cards);
            Assert.GreaterOrEqual(cards.Count, 4, "Expected continuous 64/s sprite trail particles.");
            foreach (var card in cards)
            {
                Assert.Greater(card.AxisU.X, 0f, "Sprite AxisU should align forward along slope.");
                Assert.Greater(card.AxisU.Z, 0f, "Sprite AxisU should tilt uphill along stairs.");
                Assert.AreEqual(slope, MathF.Abs(card.AxisU.Z / card.AxisU.X), 0.15f,
                    "Sprite trail card tilt should follow stairs angle.");
            }

            var glowChild = sys.Children.FirstOrDefault(c => c.Definition.Path.EndsWith("rin_projectile_glow.vpcf", StringComparison.Ordinal));
            Assert.IsNotNull(glowChild, "Missing child rin_projectile_glow.vpcf");
            var trailRenderer = glowChild.Definition.Renderers.OfType<RenderTrails>().FirstOrDefault();
            Assert.IsNotNull(trailRenderer, "Expected RenderTrails in rin_projectile_glow.vpcf");
            var trails = new List<TrailInstance>();
            trailRenderer.Fill(glowChild, ctx, trails);
            Assert.AreEqual(1, trails.Count, "Expected 1 trail instance in rin_projectile_glow.vpcf");
            Assert.Less(trails[0].AxisV.X, 0f, "rin_projectile_glow.vpcf trail should point backward.");
            Assert.Less(trails[0].AxisV.Z, 0f, "rin_projectile_glow.vpcf trail should tilt downhill along upward slope.");
            Assert.AreEqual(slope, MathF.Abs(trails[0].AxisV.Z / trails[0].AxisV.X), 0.15f,
                "rin_projectile_glow.vpcf trail slope should follow stairs angle.");
        }
    }
}
