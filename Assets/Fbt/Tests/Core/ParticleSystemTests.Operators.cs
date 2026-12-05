using System.Numerics;
using Fbt.Vfx;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    public partial class ParticleSystemTests
    {
        sealed class FakeObject : IParticleModelObject
        {
            // These legacy sequence/scale tests need no animated bones.
            public IParticleModel Model => null;
            public Matrix4x4 Transform => Matrix4x4.Identity;
            public void GetBonePose(Matrix4x4[] pose) { }
            public float Scale { get; set; } = 1f;
            public int SequenceIndex { get; set; } = -1;
            public float SequenceRate { get; set; } = 1f;
        }

        [Test]
        public void ModelInitializers_ReadTheControlPointObject()
        {
            const string body = @"m_flConstantLifespan = 10
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 2 } ]
                m_Initializers = [
                    { _class = ""C_INIT_RadiusFromCPObject"" m_flOpStrength = 2.0 }
                    { _class = ""C_INIT_InitialSequenceFromModel"" m_flInputMax = 1000.0 m_nFieldOutput = 9 m_flOutputMax = 1000.0 m_nFieldOutputAnim = 18 }
                ]";
            var bare = Make(body);
            bare.Step(Dt);
            Assert.That(bare.Particles.Floats(Field.Radius)[0], Is.EqualTo(2f), "no object: scale 1");
            Assert.That(bare.Particles.Floats(Field.ScratchFloat)[0], Is.EqualTo(0f), "no object: fields untouched");

            var s = Make(body);
            var cp = ControlPoint.At(Vector3.Zero);
            cp.ModelObject = new FakeObject { Scale = 1.5f, SequenceIndex = 3, SequenceRate = 0.5f };
            s.SetControlPoint(0, cp);
            s.Step(Dt);
            Assert.That(s.Particles.Floats(Field.Radius)[1], Is.EqualTo(3f));
            Assert.That(s.Particles.Floats(Field.SequenceNumber)[1], Is.EqualTo(3f));
            Assert.That(s.Particles.Floats(Field.ScratchFloat)[1], Is.EqualTo(0.5f));

            var idle = Make(body);
            cp.ModelObject = new FakeObject { SequenceRate = 0.5f };
            idle.SetControlPoint(0, cp);
            idle.Step(Dt);
            Assert.That(idle.Particles.Floats(Field.ScratchFloat)[0], Is.EqualTo(1f), "no sequence: rate 1 when the anim field is set");
        }

        [Test]
        public void ControlPointChangeAge_IsZeroInTheStepAfterAMove()
        {
            // ikki_shura_afterimage: emits only while CP0 changed less than 0.01 s ago.
            var s = Make(@"m_flConstantLifespan = 10
                m_Emitters = [ { _class = ""C_OP_ContinuousEmitter"" m_flEmitRate = { m_nType = ""PF_TYPE_CONTROL_POINT_CHANGE_AGE""
                    m_nMapType = ""PF_MAP_TYPE_REMAP"" m_flInput0 = 0.0 m_flInput1 = 0.01 m_flOutput0 = 600.0 m_flOutput1 = 0.0 } } ]");
            for (int k = 0; k < 30; k++)
            {
                s.SetControlPoint(0, ControlPoint.At(new Vector3(k * 5f, 0f, 0f)));
                s.Step(Dt);
            }
            int moving = s.Particles.Count;
            Assert.That(moving, Is.GreaterThan(100));
            Run(s, 0.5f);
            Assert.That(s.Particles.Count, Is.EqualTo(moving), "standing still: no more particles");
        }

        [Test]
        public void RemapTransformOrientationToRotations_CopiesTheControlPointYaw()
        {
            var s = Make(@"m_flConstantLifespan = 10
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 1 } ]
                m_Initializers = [ { _class = ""C_INIT_RemapTransformOrientationToRotations"" m_vecRotation = [ 0.0, 0.0, 30.0 ] } ]");
            var cp = ControlPoint.At(Vector3.Zero);
            cp.Forward = Vector3.UnitY; cp.Left = -Vector3.UnitX; // turned 90° left
            s.SetControlPoint(0, cp);
            s.Step(Dt);
            var b = s.Particles;
            Assert.That(b.Floats(Field.Yaw)[0], Is.EqualTo(System.MathF.PI / 2f).Within(1e-4f));
            Assert.That(b.Floats(Field.Pitch)[0], Is.EqualTo(0f).Within(1e-4f));
            Assert.That(b.Floats(Field.Roll)[0], Is.EqualTo(System.MathF.PI / 6f).Within(1e-4f));
        }

        [Test]
        public void Orient2DRelToCP_FacesAwayFromThePointInXY()
        {
            var s = Make(@"m_flConstantLifespan = 10
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 1 } ]
                m_Initializers = [ { _class = ""C_INIT_Orient2DRelToCP"" m_nCP = 1 m_nFieldOutput = 12 m_flRotOffset = -10.0 } ]");
            s.SetControlPoint(1, ControlPoint.At(new Vector3(0f, -10f, 50f)));
            s.Step(Dt);
            // Particle at the origin is +Y of the point: atan2(10, 0) + pi = 1.5 pi.
            Assert.That(s.Particles.Floats(Field.Yaw)[0], Is.EqualTo(1.5f * System.MathF.PI - 10f * System.MathF.PI / 180f).Within(1e-5f));
        }

        [Test]
        public void Disabled_IsNotSteppedAndCountsAsFinished()
        {
            var s = Make(@"m_flConstantLifespan = 10
                m_Emitters = [ { _class = ""C_OP_ContinuousEmitter"" } ]");
            s.Disabled = true;
            Run(s, 0.5f);
            Assert.That(s.Particles.Count, Is.EqualTo(0));
            Assert.That(s.IsFinished, Is.True);
        }

        [Test]
        public void UnknownClass_IsReportedAndSkipped()
        {
            var s = Make(@"m_Operators = [ { _class = ""C_OP_NotAThing"" } ]");
            Assert.That(s.Definition.Unsupported, Is.EquivalentTo(new[] { "C_OP_NotAThing" }));
        }

        [Test]
        public void EndCapChild_StartsOnlyAtEndCap()
        {
            var child = new ParticleSystemDefinition("child.vpcf", @"{ m_flConstantLifespan = 5
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 3 } ] }", null);
            var parent = new ParticleSystemDefinition("parent.vpcf",
                @"{ m_Children = [ { m_ChildRef = resource:""child.vpcf"" m_bEndCap = true } ] }", p => child);
            var s = new ParticleSystem(parent, 1);
            Run(s, 0.5f);
            Assert.That(s.Children[0].Particles.Count, Is.EqualTo(0));
            s.EndCap();
            s.Step(Dt);
            Assert.That(s.Children[0].Particles.Count, Is.EqualTo(3));
        }

        [Test]
        public void SetChildControlPoints_PlacesPointsOnChildrenOfTheGroupOnly_AndTheirChildren()
        {
            var grandchild = new ParticleSystemDefinition("gc.vpcf", "{ }", null);
            var inGroup = new ParticleSystemDefinition("a.vpcf", @"{ m_nGroupID = 2 m_Children = [ { m_ChildRef = ""gc.vpcf"" } ] }", p => grandchild);
            var other = new ParticleSystemDefinition("b.vpcf", "{ }", null);
            var parent = new ParticleSystemDefinition("parent.vpcf", @"{ m_flConstantLifespan = 10
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 3 } ]
                m_Initializers = [ { _class = ""C_INIT_CreateWithinSphereTransform"" } ]
                m_Operators = [ { _class = ""C_OP_SetChildControlPoints"" m_nChildGroupID = 2 m_nFirstControlPoint = 4 m_nNumControlPoints = 2 m_bReverse = true } ]
                m_Children = [ { m_ChildRef = ""a.vpcf"" }, { m_ChildRef = ""b.vpcf"" } ] }", p => p == "a.vpcf" ? inGroup : other);
            var s = new ParticleSystem(parent, 1);
            s.SetControlPoint(0, ControlPoint.At(new Vector3(100f, 0f, 0f)));
            s.Step(Dt);

            var pos = s.Particles.Vectors(Field.Position);
            var a = s.Children[0];
            Assert.That(a.ControlPoint(4).Position, Is.EqualTo(pos[2]), "reversed: the last particle first");
            Assert.That(a.ControlPoint(5).Position, Is.EqualTo(pos[1]));
            Assert.That(a.Children[0].ControlPoint(4).Position, Is.EqualTo(pos[2]), "passed on to the child's children");
            Assert.That(s.Children[1].IsControlPointSet(4), Is.False, "another group");
        }

        [Test]
        public void RemapTransformVisibilityToScalar_WritesTheFullyVisibleValue()
        {
            var s = Make(@"m_flConstantLifespan = 10
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 1 } ]
                m_Operators = [ { _class = ""C_OP_RemapTransformVisibilityToScalar"" m_nFieldOutput = 16 m_flOutputMin = 0.2 m_flOutputMax = 3 m_nSetMethod = ""PARTICLE_SET_SCALE_INITIAL_VALUE"" } ]");
            s.Step(Dt);
            Assert.That(s.Particles.Floats(Field.AlphaAlternate)[0], Is.EqualTo(1f).Within(1e-5f), "alpha output max clamps to 1, times initial 1");
        }

        [Test]
        public void SetControlPointsToModelParticles_PositionFromParticles_UnlessFollowingAnAttachment()
        {
            const string body = @"m_flConstantLifespan = 10
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 2 } ]
                m_Initializers = [ { _class = ""C_INIT_CreateWithinSphereTransform"" } ]
                m_Operators = [ { _class = ""C_OP_SetControlPointsToModelParticles"" m_nFirstControlPoint = 3 m_nNumControlPoints = 5 m_nFirstSourcePoint = 1 {0} } ]";
            var s = Make(body.Replace("{0}", ""));
            s.SetControlPoint(0, ControlPoint.At(new Vector3(50f, 0f, 0f)));
            s.Step(Dt);
            var binding = (SetControlPointsToModelParticles)s.Definition.Operators[0];
            Assert.That(binding.ActiveCount(s.Particles.Count), Is.EqualTo(1), "particles from the first source point on");
            Assert.That(s.ControlPoint(3).Position, Is.EqualTo(s.Particles.Vectors(Field.Position)[1]));
            Assert.That(s.IsControlPointSet(4), Is.False);

            var attached = Make(body.Replace("{0}", @"m_bAttachment = true m_AttachmentName = ""attach_sword1"""));
            attached.Step(Dt);
            Assert.That(attached.IsControlPointSet(3), Is.False, "no model renderer: nothing to take the attachment from");
            Assert.That(((SetControlPointsToModelParticles)attached.Definition.Operators[0]).Attachment, Is.EqualTo("attach_sword1"));
        }

        [Test]
        public void PreSimulation_EndsWhereItsLastStepEnds_NoParticleIsBornAfterTheAge()
        {
            // VRF Resimulate: 0.35 s in 0.1 s steps runs to 0.4 and leaves the clock there.
            var s = Make(@"m_flPreSimulationTime = 0.35 m_flConstantLifespan = 10
                m_Emitters = [ { _class = ""C_OP_ContinuousEmitter"" m_flEmitRate = 15 } ]");
            s.Step(Dt);
            Assert.That(s.Age, Is.EqualTo(0.4f).Within(1e-4f));
            var created = s.Particles.Floats(Field.CreationTime);
            for (int i = 0; i < s.Particles.Count; i++) Assert.That(created[i], Is.LessThanOrEqualTo(s.Age + 1e-5f));
        }

        [Test]
        public void ParticleBuffer_LazyFieldsAndDynamicGrowth_PreserveConstantsInitialsAndCompaction()
        {
            var b = new ParticleBuffer(100);
            b.ConstantFloats[(int)Field.Radius] = 12f;
            b.ConstantVectors[(int)Field.Color] = new Vector3(0.2f, 0.4f, 0.8f);
            Assert.That(b.HasField(Field.Radius), Is.False);
            Assert.That(b.TryFloats(Field.Radius), Is.Null);

            int col = b.AddColumn(7f);
            for (int i = 0; i < 40; i++)
            {
                int idx = b.Add();
                Assert.That(idx, Is.EqualTo(i));
                b.Floats(Field.Radius)[idx] = 100f + i;
                b.Column(col)[idx] = 200f + i;
            }
            b.SaveInitial(0);
            // Access Color lazily AFTER SaveInitial and growth past 16: must still hold constants everywhere.
            Assert.That(b.Vectors(Field.Color)[39], Is.EqualTo(new Vector3(0.2f, 0.4f, 0.8f)));
            Assert.That(b.InitialVectors(Field.Color)[39], Is.EqualTo(new Vector3(0.2f, 0.4f, 0.8f)));

            b.Floats(Field.Radius)[5] = 999f;
            b.Kill(0);
            b.Kill(4);
            b.PruneKilled();
            Assert.That(b.Count, Is.EqualTo(38));
            Assert.That(b.Floats(Field.Radius)[3], Is.EqualTo(999f));
            Assert.That(b.InitialFloats(Field.Radius)[3], Is.EqualTo(105f));
            Assert.That(b.Column(col)[3], Is.EqualTo(205f));
        }

        [Test]
        public void SpriteCardUniforms_ResetOpaqueAcrossReusedUniforms()
        {
            var s = Make(@"m_nMaxParticles = 4 m_flConstantLifespan = 1
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 2 } ]
                m_Renderers = [
                    { _class = ""C_OP_RenderRopes"" m_bDrawAsOpaque = true }
                    { _class = ""C_OP_RenderSprites"" }
                ]");
            s.Step(Dt);
            var ctx = new RenderContext();
            var u = new SpritecardUniforms();
            ((SpriteCard)s.Definition.Renderers[0]).Uniforms(s, ctx, u);
            Assert.That(u.Opaque, Is.True);
            ((SpriteCard)s.Definition.Renderers[1]).Uniforms(s, ctx, u);
            Assert.That(u.Opaque, Is.False);
        }

        [Test]
        public void CreateOnModel_WithoutBoundModel_PlacesParticlesAtControlPoint()
        {
            var s = Make(@"m_bShouldHitboxesFallbackToRenderBounds = false m_nMaxParticles = 4 m_flConstantLifespan = 1
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 4 } ]
                m_Initializers = [ { _class = ""C_INIT_CreateOnModel"" } ]");
            var cp = new Vector3(450f, -320f, 12f);
            s.SetControlPoint(0, ControlPoint.At(cp));
            s.Step(Dt);
            var pos = s.Particles.Vectors(Field.Position);
            for (int i = 0; i < s.Particles.Count; i++) Assert.That(pos[i], Is.EqualTo(cp));
        }

        [Test]
        public void ParticleSystem_Reset_MatchesFreshInstanceWithChildren()
        {
            var childDef = new ParticleSystemDefinition("child", @"{
                m_nMaxParticles = 8 m_flConstantLifespan = 0.5
                m_Emitters = [ { _class = ""C_OP_ContinuousEmitter"" m_flEmitRate = 30 } ]
                m_Initializers = [ { _class = ""C_INIT_CreateWithinSphereTransform"" m_fRadiusMax = 20 } ]
                m_Operators = [ { _class = ""C_OP_Decay"" } { _class = ""C_OP_BasicMovement"" } ]
            }", null);
            var rootDef = new ParticleSystemDefinition("root", @"{
                m_nMaxParticles = 8 m_flConstantLifespan = 0.5
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 4 } ]
                m_Initializers = [
                    { _class = ""C_INIT_CreateWithinSphereTransform"" m_fRadiusMax = 15 }
                    { _class = ""C_INIT_PositionWarp"" m_nScaleControlPointNumber = 4 }
                ]
                m_Operators = [ { _class = ""C_OP_Decay"" } { _class = ""C_OP_BasicMovement"" } ]
                m_Children = [ { m_ChildRef = ""child"" m_flDelay = 0.05 } ]
            }", _ => childDef);

            var pooled = new ParticleSystem(rootDef, seed: 7);
            pooled.SetControlPoint(0, ControlPoint.At(new Vector3(100f, 50f, 0f)));
            for (int f = 0; f < 10; f++) pooled.Step(Dt);
            pooled.EndCap();
            for (int f = 0; f < 5; f++) pooled.Step(Dt);

            pooled.Reset(seed: 42);
            var fresh = new ParticleSystem(rootDef, seed: 42);
            var cp0 = ControlPoint.At(new Vector3(-200f, 300f, 10f));
            pooled.SetControlPoint(0, cp0);
            fresh.SetControlPoint(0, cp0);
            Assert.That(pooled.ControlPoint(4).Position, Is.EqualTo(Vector3.One), "PositionWarp scale CP restored");

            for (int f = 0; f < 8; f++) { pooled.Step(Dt); fresh.Step(Dt); }
            Assert.That(pooled.Particles.Count, Is.EqualTo(fresh.Particles.Count));
            Assert.That(pooled.Children[0].Particles.Count, Is.EqualTo(fresh.Children[0].Particles.Count));
            for (int i = 0; i < fresh.Particles.Count; i++)
                Assert.That(pooled.Particles.Vectors(Field.Position)[i], Is.EqualTo(fresh.Particles.Vectors(Field.Position)[i]));
            for (int i = 0; i < fresh.Children[0].Particles.Count; i++)
                Assert.That(pooled.Children[0].Particles.Vectors(Field.Position)[i], Is.EqualTo(fresh.Children[0].Particles.Vectors(Field.Position)[i]));
        }

        [Test]
        public void SpriteCard_CanBatch_ReflectsBlendModeOpacityAndStaticUniforms()
        {
            var def = new ParticleSystemDefinition("batch", @"{
                m_Renderers = [
                    { _class = ""C_OP_RenderSprites"" m_nOutputBlendMode = ""PARTICLE_OUTPUT_BLEND_MODE_ADD"" }
                    { _class = ""C_OP_RenderRopes"" m_nOutputBlendMode = ""PARTICLE_OUTPUT_BLEND_MODE_LIGHTEN"" }
                    { _class = ""C_OP_RenderSprites"" m_nOutputBlendMode = ""PARTICLE_OUTPUT_BLEND_MODE_MOD2X"" }
                    { _class = ""C_OP_RenderSprites"" m_nOutputBlendMode = ""PARTICLE_OUTPUT_BLEND_MODE_ALPHA"" }
                    { _class = ""C_OP_RenderRopes"" m_nOutputBlendMode = ""PARTICLE_OUTPUT_BLEND_MODE_ADD"" m_bDrawAsOpaque = true }
                    { _class = ""C_OP_RenderSprites"" m_nOutputBlendMode = ""PARTICLE_OUTPUT_BLEND_MODE_ADD""
                      m_flOverbrightFactor = { m_nType = ""PF_TYPE_COLLECTION_AGE"" } }
                ]
            }", null);
            Assert.That(((SpriteCard)def.Renderers[0]).CanBatch, Is.True);
            Assert.That(((SpriteCard)def.Renderers[1]).CanBatch, Is.True);
            Assert.That(((SpriteCard)def.Renderers[2]).CanBatch, Is.False, "MOD2X is not commutative with ALPHA/ADD");
            Assert.That(((SpriteCard)def.Renderers[3]).CanBatch, Is.False);
            Assert.That(((SpriteCard)def.Renderers[4]).CanBatch, Is.False);
            Assert.That(((SpriteCard)def.Renderers[5]).HasStaticUniforms, Is.False);
            Assert.That(((SpriteCard)def.Renderers[5]).CanBatch, Is.False);
        }

        [Test]
        public void InitialAttributeInputs_ReadCurrentDuringInit_AndNeverLeakAcrossReset()
        {
            var def = new ParticleSystemDefinition("init_read", @"{
                m_nMaxParticles = 4 m_flConstantLifespan = 1 m_flConstantRadius = 2
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 1 } ]
                m_Initializers = [
                    { _class = ""C_INIT_InitFloat"" m_nOutputField = 3
                      m_InputValue = { m_nType = ""PF_TYPE_CONTROL_POINT_COMPONENT"" m_nControlPoint = 1 m_nVectorComponent = 0 } }
                    { _class = ""C_INIT_InitFloat"" m_nOutputField = 18
                      m_InputValue = { m_nType = ""PF_TYPE_PARTICLE_INITIAL_FLOAT"" m_nScalarAttribute = 3 } }
                ]
            }", null);

            var sys = new ParticleSystem(def, seed: 1);
            sys.SetControlPoint(1, ControlPoint.At(new Vector3(17f, 0f, 0f)));
            sys.Step(Dt);
            Assert.That(sys.Particles.Floats(Field.ScratchFloat)[0], Is.EqualTo(17f).Within(1e-4f));

            sys.Reset(seed: 2);
            sys.SetControlPoint(1, ControlPoint.At(new Vector3(5f, 0f, 0f)));
            sys.Step(Dt);
            Assert.That(sys.Particles.Floats(Field.ScratchFloat)[0], Is.EqualTo(5f).Within(1e-4f));
        }

        [Test]
        public void MinimumTimeStep_UsesRequestedAgeGate_WithoutSpeedup()
        {
            var def = new ParticleSystemDefinition("min_step", @"{
                m_nMaxParticles = 4 m_flConstantLifespan = 5 m_flMinimumTimeStep = 0.05
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 1 } ]
            }", null);
            var sys = new ParticleSystem(def, seed: 1);
            // 60 frames of 1/60 s = 1.0 s real time; must not jump to 60 * 0.05 = 3.0 s.
            for (int f = 0; f < 60; f++) sys.Step(1f / 60f);
            Assert.That(sys.Age, Is.InRange(0.95f, 1.06f));
        }

        [Test]
        public void EndCap_ThawsFrozenSystem_AndFinishes()
        {
            var def = new ParticleSystemDefinition("frozen", @"{
                m_nMaxParticles = 4 m_flConstantLifespan = 10 m_flStopSimulationAfterTime = 0.05
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 2 } ]
                m_Operators = [ { _class = ""C_OP_Decay"" } ]
            }", null);
            var sys = new ParticleSystem(def, seed: 1);
            for (int f = 0; f < 10; f++) sys.Step(Dt);
            Assert.That(sys.Particles.Count, Is.EqualTo(2));
            sys.EndCap();
            sys.Step(Dt);
            Assert.That(sys.Particles.Count, Is.EqualTo(0));
            Assert.That(sys.IsFinished, Is.True);
        }

        [Test]
        public void PreSimulate_AdvancesChildren_AndRespectsStepCap()
        {
            var childDef = new ParticleSystemDefinition("child", @"{
                m_nMaxParticles = 4 m_flConstantLifespan = 5
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 1 } ]
            }", null);
            var rootDef = new ParticleSystemDefinition("root", @"{
                m_nMaxParticles = 4 m_flPreSimulationTime = 0.5
                m_Children = [ { m_ChildRef = ""child"" m_flDelay = 0.1 } ]
            }", _ => childDef);
            var sys = new ParticleSystem(rootDef, seed: 1);
            sys.Step(Dt);
            Assert.That(sys.Children[0].Age, Is.EqualTo(0.4f).Within(1e-3f));
            Assert.That(sys.Children[0].Particles.Count, Is.EqualTo(1));
        }

        [Test]
        public void OutOfRangeControlPoint_AndNonScalarAttribute_DoNotCrashOrOverwriteCp0()
        {
            var def = new ParticleSystemDefinition("safe_cp", @"{
                m_nMaxParticles = 4 m_flConstantLifespan = 1
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 1 } ]
                m_Initializers = [
                    { _class = ""C_INIT_InitFloat"" m_nOutputField = 3
                      m_InputValue = { m_nType = ""PF_TYPE_PARTICLE_FLOAT"" m_nScalarAttribute = 0 } }
                ]
            }", null);
            var sys = new ParticleSystem(def, seed: 1);
            sys.SetControlPoint(0, ControlPoint.At(new Vector3(10f, 20f, 30f)));
            sys.SetControlPoint(-1, ControlPoint.At(new Vector3(999f, 999f, 999f)));
            sys.SetControlPointPosition(99, new Vector3(888f, 888f, 888f));
            Assert.That(sys.ControlPoint(0).Position, Is.EqualTo(new Vector3(10f, 20f, 30f)));
            Assert.That(sys.ControlPoint(-1).Position, Is.EqualTo(Vector3.Zero));
            Assert.That(sys.IsControlPointSet(-1), Is.False);
            Assert.DoesNotThrow(() => sys.Step(Dt));
            Assert.That(sys.Particles.Floats(Field.Radius)[0], Is.EqualTo(0f));
        }

        [Test]
        public void OrientationOnlyChange_StampsControlPointChangeTime_ModelBindDoesNot()
        {
            var def = new ParticleSystemDefinition("cp_stamp", @"{ m_nMaxParticles = 2 }", null);
            var sys = new ParticleSystem(def, seed: 1);
            sys.SetControlPoint(0, ControlPoint.At(Vector3.Zero));
            sys.Step(0.1f);
            float t0 = sys.ControlPointChangeTime(0);
            sys.Step(0.1f);
            sys.SetControlPointModel(0, null, null);
            Assert.That(sys.ControlPointChangeTime(0), Is.EqualTo(t0));
            var rotated = ControlPoint.At(Vector3.Zero);
            rotated.Forward = Vector3.UnitY;
            rotated.Left = -Vector3.UnitX;
            sys.SetControlPoint(0, rotated);
            sys.Step(0.1f);
            Assert.That(sys.ControlPointChangeTime(0), Is.GreaterThan(t0));
        }

        [Test]
        public void FunctionsBias_Trace_NoiseEmitterRestart_AndRopeSimulate_WorkWithoutNaN()
        {
            // Functions.Bias boundary guards (no NaN at bias 0 or 1).
            var biasDef = new ParticleSystemDefinition("bias", @"{
                m_nMaxParticles = 4 m_flConstantLifespan = 1
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 2 } ]
                m_Initializers = [
                    { _class = ""C_INIT_RemapParticleCountToScalar"" m_nFieldOutput = 3 m_flRemapBias = 0.0 m_nInputMax = 1 }
                ]
            }", null);
            var biasSys = new ParticleSystem(biasDef, seed: 1);
            biasSys.Step(Dt);
            Assert.That(float.IsNaN(biasSys.Particles.Floats(Field.Radius)[1]), Is.False);

            // NoiseEmitter restarts its finite window on Restart().
            var noiseDef = new ParticleSystemDefinition("noise_restart", @"{
                m_nMaxParticles = 32 m_flConstantLifespan = 0.05
                m_Emitters = [
                    { _class = ""C_OP_NoiseEmitter"" m_flEmissionDuration = 0.05 m_flOutputMin = 100 m_flOutputMax = 100 }
                ]
                m_Operators = [ { _class = ""C_OP_Decay"" } ]
            }", null);
            var noiseSys = new ParticleSystem(noiseDef, seed: 1);
            for (int f = 0; f < 10; f++) noiseSys.Step(Dt);
            Assert.That(noiseSys.Particles.Count, Is.EqualTo(0));
            noiseSys.Restart();
            noiseSys.Step(Dt);
            Assert.That(noiseSys.Particles.Count, Is.GreaterThan(0));

            // RenderRopes populates RopeSegmentData during Step() without calling Fill().
            var ropeDef = new ParticleSystemDefinition("rope_sim", @"{
                m_nMaxParticles = 8 m_flConstantLifespan = 2
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 3 } ]
                m_Renderers = [ { _class = ""C_OP_RenderRopes"" m_bSortBySegmentID = true } ]
            }", null);
            var ropeSys = new ParticleSystem(ropeDef, seed: 1);
            ropeSys.Step(Dt);
            var segData = ropeSys.Particles.Vectors(Field.RopeSegmentData);
            Assert.That(segData[0], Is.EqualTo(new Vector3(0f, 0f, 2f)));
            Assert.That(segData[1], Is.EqualTo(new Vector3(1f, 0.5f, 2f)));
            Assert.That(segData[2], Is.EqualTo(new Vector3(2f, 1f, 2f)));

            // RenderSprites handles zero Normal without NaN.
            var spriteDef = new ParticleSystemDefinition("zero_normal", @"{
                m_nMaxParticles = 2 m_flConstantLifespan = 2 m_flConstantRadius = 10
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 1 } ]
                m_Initializers = [ { _class = ""C_INIT_InitVec"" m_nOutputField = 21 m_InputValue = [ 0, 0, 0 ] } ]
                m_Renderers = [ { _class = ""C_OP_RenderSprites"" m_nOrientationType = ""PARTICLE_ORIENTATION_SCREENALIGN_TO_PARTICLE_NORMAL"" } ]
            }", null);
            var spriteSys = new ParticleSystem(spriteDef, seed: 1);
            spriteSys.Step(Dt);
            var cards = new System.Collections.Generic.List<CardInstance>();
            var ctx = new RenderContext { Camera = new RenderView { Location = new Vector3(0, -100, 100), Forward = Vector3.UnitY, Right = Vector3.UnitX, Up = Vector3.UnitZ, ProjectionM22 = 1f, WindowSize = new Vector2(1280, 720) } };
            ((RenderSprites)spriteDef.Renderers[0]).Fill(spriteSys, ctx, cards);
            Assert.That(cards.Count, Is.EqualTo(1));
            Assert.That(float.IsNaN(cards[0].AxisU.X) || float.IsNaN(cards[0].AxisV.X), Is.False);
        }

        [Test]
        public void RotateVector_RotatesFieldAroundAxis_RespectsScaleNormalizeAndStrength()
        {
            // Fixed Z axis, 90 deg/s, scale 2 -> 180 deg/s; starting Normal = (2, 0, 0), dt = 0.5s -> 90 deg around Z = (0, 2, 0) -> normalized (0, 1, 0).
            var normSys = Make(@"m_nMaxParticles = 4 m_flConstantLifespan = 5 m_flMaximumTimeStep = 0.5 m_ConstantNormal = [ 2, 0, 0 ]
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 1 } ]
                m_Operators = [
                    { _class = ""C_OP_RotateVector"" m_vecRotAxisMin = [ 0, 0, 2 ] m_vecRotAxisMax = [ 0, 0, 2 ]
                      m_flRotRateMin = 90 m_flRotRateMax = 90 m_flScale = 2 m_bNormalize = true }
                ]");
            Assert.That(normSys.Definition.Unsupported, Is.Empty);
            normSys.Step(0.5f); // first frame spawns + advances 0.5s -> 90 deg around +Z
            var n = normSys.Particles.Vectors(Field.Normal)[0];
            Assert.That(n.X, Is.EqualTo(0f).Within(1e-4f));
            Assert.That(n.Y, Is.EqualTo(1f).Within(1e-4f));
            Assert.That(n.Z, Is.EqualTo(0f).Within(1e-4f));

            // m_bNormalize = false preserves vector length and m_flOpStrength blends toward rotated result.
            var unnormSys = Make(@"m_nMaxParticles = 4 m_flConstantLifespan = 5 m_flMaximumTimeStep = 0.5 m_ConstantNormal = [ 2, 0, 0 ]
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 1 } ]
                m_Operators = [
                    { _class = ""C_OP_RotateVector"" m_vecRotAxisMin = [ 0, 0, 1 ] m_vecRotAxisMax = [ 0, 0, 1 ]
                      m_flRotRateMin = 180 m_flRotRateMax = 180 m_bNormalize = false m_flOpStrength = 0.5 }
                ]");
            unnormSys.Step(0.5f); // current=(2,0,0), rotated=(0,2,0), lerp 0.5 -> (1,1,0)
            var u = unnormSys.Particles.Vectors(Field.Normal)[0];
            Assert.That(u.X, Is.EqualTo(1f).Within(1e-4f));
            Assert.That(u.Y, Is.EqualTo(1f).Within(1e-4f));
            Assert.That(u.Z, Is.EqualTo(0f).Within(1e-4f));

            // Real Li Shuwen T crimson core/sphere assets load with zero unsupported classes and spin Normal.
            string corePath = System.IO.Path.Combine(UnityEngine.Application.dataPath, "Art/Vfx/Resources/vfx/particles/custom/li_shuwen/li_shuwen_t_crimson_core.vpcf.txt");
            if (System.IO.File.Exists(corePath))
            {
                var def = new ParticleSystemDefinition("particles/custom/li_shuwen/li_shuwen_t_crimson_core.vpcf", System.IO.File.ReadAllText(corePath), null);
                Assert.That(def.Unsupported, Is.Empty);
                var s = new ParticleSystem(def, seed: 7);
                s.Step(Dt);
                var before = s.Particles.Vectors(Field.Normal)[0];
                s.Step(Dt);
                var after = s.Particles.Vectors(Field.Normal)[0];
                Assert.That(Vector3.Distance(before, after), Is.GreaterThan(1e-4f));
                Assert.That(after.Length(), Is.EqualTo(1f).Within(1e-4f));
            }
        }
    }
}
