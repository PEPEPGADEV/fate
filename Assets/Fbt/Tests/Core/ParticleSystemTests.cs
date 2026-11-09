using System.Numerics;
using Fbt.Vfx;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    public class ParticleSystemTests
    {
        const float Dt = 1f / 60f;

        static ParticleSystem Make(string body, int seed = 1) =>
            new ParticleSystem(new ParticleSystemDefinition("test.vpcf", "{ _class = \"CParticleSystemDefinition\" " + body + " }", null), seed);

        static void Run(ParticleSystem s, float seconds)
        {
            for (float t = 0f; t < seconds - 1e-4f; t += Dt) s.Step(Dt);
        }

        [Test]
        public void InstantaneousEmitter_EmitsAtStartTime_DecayKillsAfterLifespan()
        {
            var s = Make(@"m_flConstantLifespan = 0.5
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 5 m_flStartTime = 0.2 } ]
                m_Operators = [ { _class = ""C_OP_Decay"" } ]");

            Run(s, 0.1f);
            Assert.That(s.Particles.Count, Is.EqualTo(0));
            Run(s, 0.2f);
            Assert.That(s.Particles.Count, Is.EqualTo(5));
            Run(s, 0.6f);
            Assert.That(s.Particles.Count, Is.EqualTo(0));
            Assert.That(s.IsFinished, Is.True);
        }

        [Test]
        public void ContinuousEmitter_EmitsAtRate()
        {
            var s = Make(@"m_flConstantLifespan = 10
                m_Emitters = [ { _class = ""C_OP_ContinuousEmitter"" m_flEmitRate = 30 } ]");
            Run(s, 1f);
            Assert.That(s.Particles.Count, Is.InRange(29, 31));
        }

        [Test]
        public void PositionLock_ParticlesFollowControlPoint()
        {
            var s = Make(@"m_flConstantLifespan = 10
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 1 } ]
                m_Initializers = [ { _class = ""C_INIT_CreateWithinSphereTransform"" } ]
                m_Operators = [ { _class = ""C_OP_PositionLock"" } ]");
            s.Step(Dt);
            s.SetControlPoint(0, ControlPoint.At(new Vector3(100f, 0f, 0f)));
            s.Step(Dt);
            Assert.That(s.Particles.Vectors(Field.Position)[0].X, Is.EqualTo(100f).Within(0.01f));
        }

        [Test]
        public void FloatInput_RemapsControlPointComponent()
        {
            var s = Make(@"m_Initializers = [ { _class = ""C_INIT_InitFloat"" m_InputValue = {
                    m_nType = ""PF_TYPE_CONTROL_POINT_COMPONENT"" m_nControlPoint = 2 m_nVectorComponent = 1
                    m_nMapType = ""PF_MAP_TYPE_REMAP"" m_flInput0 = 0.0 m_flInput1 = 10.0 m_flOutput0 = 100.0 m_flOutput1 = 200.0 } } ]
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 1 } ]");
            s.SetControlPoint(2, ControlPoint.At(new Vector3(0f, 5f, 0f)));
            s.Step(Dt);
            Assert.That(s.Particles.Floats(Field.Radius)[0], Is.EqualTo(150f).Within(0.01f));
        }

        [Test]
        public void ColorInterpolate_ReachesFadeColorAtEnd()
        {
            var s = Make(@"m_flConstantLifespan = 1
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 1 } ]
                m_Operators = [ { _class = ""C_OP_ColorInterpolate"" m_ColorFade = [ 0, 0, 0 ] m_flFadeEndTime = 0.5 } ]");
            Run(s, 0.6f);
            Assert.That(s.Particles.Vectors(Field.Color)[0].X, Is.EqualTo(0f).Within(0.01f));
        }

        [Test]
        public void Noise_StaysInRangeAndVaries()
        {
            float lo = 1f, hi = -1f;
            for (int k = 0; k < 500; k++)
            {
                float n = Noise.Value3D(new Vector3(k * 0.37f, k * 0.11f, k * 0.53f));
                lo = System.Math.Min(lo, n);
                hi = System.Math.Max(hi, n);
            }
            Assert.That(lo, Is.GreaterThanOrEqualTo(-1f));
            Assert.That(hi, Is.LessThanOrEqualTo(1f));
            Assert.That(hi - lo, Is.GreaterThan(0.5f));
        }

        [Test]
        public void InitialVelocityNoise_VelocityWithinOutputRange()
        {
            // Behavior version 12: below 6 the noise would be skipped, the sphere having written the previous position first.
            var s = Make(@"m_nBehaviorVersion = 12 m_flConstantLifespan = 10
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 20 } ]
                m_Initializers = [ { _class = ""C_INIT_CreateWithinSphereTransform"" m_fRadiusMax = 200 }
                    { _class = ""C_INIT_InitialVelocityNoise"" m_vecOutputMin = [ -50, -50, 100 ] m_vecOutputMax = [ 50, 50, 200 ] } ]");
            s.Step(Dt);
            var pos = s.Particles.Vectors(Field.Position);
            var prev = s.Particles.Vectors(Field.PositionPrevious);
            for (int i = 0; i < s.Particles.Count; i++)
            {
                // Velocities on the first frame are steps over VRF's first-frame step (0.05 s).
                var v = (pos[i] - prev[i]) / 0.05f;
                Assert.That(v.X, Is.InRange(-50.01f, 50.01f));
                Assert.That(v.Z, Is.InRange(99.99f, 200.01f));
            }
        }

        [Test]
        public void InitRemapParticleCountToScalar_CountsSpawnsAcrossFrames()
        {
            var s = Make(@"m_flConstantLifespan = 10
                m_Emitters = [ { _class = ""C_OP_ContinuousEmitter"" m_flEmitRate = 60 } ]
                m_Initializers = [ { _class = ""C_INIT_RemapParticleCountToScalar"" m_nInputMax = 4 m_flOutputMin = 10 m_flOutputMax = 50 } ]");
            Run(s, 0.2f);
            var r = s.Particles.Floats(Field.Radius);
            Assert.That(r[0], Is.EqualTo(10f).Within(0.01f));
            Assert.That(r[2], Is.EqualTo(30f).Within(0.01f));
            Assert.That(r[6], Is.EqualTo(50f).Within(0.01f));
        }

        [Test]
        public void FadeAndKill_FadesOutThenKills()
        {
            var s = Make(@"m_flConstantLifespan = 1
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 1 } ]
                m_Operators = [ { _class = ""C_OP_FadeAndKill"" m_flEndFadeInTime = 0 m_flStartFadeOutTime = 0.5 } ]");
            Run(s, 0.25f);
            Assert.That(s.Particles.Floats(Field.Alpha)[0], Is.EqualTo(1f).Within(0.01f));
            Run(s, 0.5f);
            Assert.That(s.Particles.Floats(Field.Alpha)[0], Is.EqualTo(0.5f).Within(0.06f));
            Run(s, 0.3f);
            Assert.That(s.Particles.Count, Is.EqualTo(0));
        }

        [Test]
        public void RampScalarLinearSimple_RampsOnlyInsideWindow()
        {
            var s = Make(@"m_flConstantLifespan = 1 m_flConstantRadius = 0
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 1 } ]
                m_Operators = [ { _class = ""C_OP_RampScalarLinearSimple"" m_Rate = 100 m_flEndTime = 0.5 } ]");
            Run(s, 0.9f);
            Assert.That(s.Particles.Floats(Field.Radius)[0], Is.EqualTo(50f).Within(2f));
        }

        [Test]
        public void RenderTrails_StretchesBackAlongMotion()
        {
            // Moving +X at 600 u/s; trail length 0.1 s в†’ 60 units behind the head, width 2 Г— radius 5.
            var s = Make(@"m_flConstantLifespan = 10
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 1 } ]
                m_Initializers = [ { _class = ""C_INIT_CreateWithinSphereTransform"" m_LocalCoordinateSystemSpeedMin = [ 600, 0, 0 ] m_LocalCoordinateSystemSpeedMax = [ 600, 0, 0 ] } ]
                m_Operators = [ { _class = ""C_OP_BasicMovement"" } ]
                m_Renderers = [ { _class = ""C_OP_RenderTrails"" m_vecTexturesInput = [ { m_hTexture = ""materials/t.vtex"" } ] } ]");
            Run(s, 0.5f);
            var trail = (RenderTrails)s.Definition.Renderers[0];
            var records = new System.Collections.Generic.List<TrailInstance>();
            trail.Fill(s, Context(new Vector3(0f, 0f, 1000f)), records);
            Assert.That(records.Count, Is.EqualTo(1));
            var t = records[0];
            var along = new Vector3(t.AxisV.X, t.AxisV.Y, t.AxisV.Z);
            Assert.That(along.Length() * 2f, Is.EqualTo(60f).Within(0.5f));
            Assert.That(along.X, Is.LessThan(0f)); // runs back from the head
            Assert.That(t.CenterTailAlpha.X, Is.EqualTo(s.Particles.Vectors(Field.Position)[0].X - 30f).Within(0.5f));
            Assert.That(t.AxisU.W, Is.EqualTo(5f).Within(0.01f)); // head half width = radius
        }

        [Test]
        public void RenderRopes_PassesThroughParticlesWithWorldV()
        {
            var s = Make(@"m_flConstantLifespan = 10
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 3 } ]
                m_Renderers = [ { _class = ""C_OP_RenderRopes"" m_flTextureVWorldSize = 50 m_vecTexturesInput = [ { m_hTexture = ""materials/t.vtex"" } ] } ]");
            s.Step(Dt);
            var pos = s.Particles.Vectors(Field.Position);
            for (int i = 0; i < 3; i++) pos[i] = new Vector3(i * 100f, 0f, 0f);
            var rope = (RenderRopes)s.Definition.Renderers[0];
            var records = new System.Collections.Generic.List<RopeVertex>();
            var ctx = Context(new Vector3(100f, 0f, 1000f));
            rope.Fill(s, ctx, records);
            // Screen coverage 200 * 1 / 1000 в†’ sqrt * 1024 / 3 nodes * 0.1 = 15 subdivisions в†’ 16 per segment.
            Assert.That(records.Count / 4, Is.EqualTo(32));
            // The last quad ends on the last particle; V is the raw arc length, mapped by 1 / 50 in the shader.
            var end = (records[records.Count - 3].Position + records[records.Count - 2].Position) / 2f;
            Assert.That(end.X, Is.EqualTo(200f).Within(0.01f));
            Assert.That(records[records.Count - 2].CornerV.Z, Is.EqualTo(200f).Within(0.01f));
            var u = new SpritecardUniforms();
            rope.Uniforms(s, ctx, u);
            Assert.That(u.uRopeVMapping.Y, Is.EqualTo(1f / 50f).Within(1e-6f));
        }

        [Test]
        public void TextureControls_RotationInRadiansWithoutSheet()
        {
            var s = Make(@"m_Renderers = [ { _class = ""C_OP_RenderRopes"" m_flRadiusScale = 1.5 m_vecTexturesInput = [ { m_hTexture = ""materials/t.vtex""
                m_TextureControls = { m_flFinalTextureUVRotation = 90.0 m_flFinalTextureScaleU = 2.0 } } ] } ]");
            var r = (SpriteCard)s.Definition.Renderers[0];
            var u = new SpritecardUniforms();
            r.Uniforms(s, Context(Vector3.Zero), u);
            Assert.That(u.uLayerUvRotation[0], Is.EqualTo(System.MathF.PI / 2f).Within(1e-5f));
            Assert.That(u.uLayerUvScaleOffset[0].X, Is.EqualTo(2f));
            Assert.That(r.RadiusScale.Eval(s), Is.EqualTo(1.5f));
        }

        static RenderContext Context(Vector3 camera) => new RenderContext
        {
            Camera = new RenderView
            {
                Location = camera, Forward = Vector3.Normalize(-camera == Vector3.Zero ? -Vector3.UnitZ : -camera),
                Right = Vector3.UnitX, Up = Vector3.UnitY, ProjectionM22 = 1f, WindowSize = new Vector2(1920f, 1080f),
            },
        };

        [Test]
        public void BehaviorVersionBelow6_FirstWriterWins()
        {
            const string body = @"m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 1 } ]
                m_Initializers = [ { _class = ""C_INIT_InitFloat"" m_InputValue = 10 }
                    { _class = ""C_INIT_InitFloat"" m_InputValue = 20 } ]";
            var old = Make("m_nBehaviorVersion = 5 " + body);
            old.Step(Dt);
            Assert.That(old.Particles.Floats(Field.Radius)[0], Is.EqualTo(10f));
            var current = Make("m_nBehaviorVersion = 12 " + body);
            current.Step(Dt);
            Assert.That(current.Particles.Floats(Field.Radius)[0], Is.EqualTo(20f));
        }

        [Test]
        public void ContinuousEmitter_SpreadsCreationTimesOverTheStep()
        {
            var s = Make(@"m_flConstantLifespan = 10
                m_Emitters = [ { _class = ""C_OP_ContinuousEmitter"" m_flEmitRate = 600 } ]");
            s.Step(Dt);
            s.Step(Dt);
            var created = s.Particles.Floats(Field.CreationTime);
            Assert.That(s.Particles.Count, Is.InRange(19, 21));
            Assert.That(created[s.Particles.Count - 1] - created[0], Is.GreaterThan(Dt * 0.8f));
        }

        [Test]
        public void KilledParentParticles_EmitInChild()
        {
            var child = new ParticleSystemDefinition("child.vpcf", @"{ _class = ""CParticleSystemDefinition"" m_flConstantLifespan = 10
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 2 m_flInitFromKilledParentParticles = 1.0 } ] }", null);
            var parent = new ParticleSystemDefinition("parent.vpcf", @"{ _class = ""CParticleSystemDefinition"" m_flConstantLifespan = 0.1
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 3 } ]
                m_Operators = [ { _class = ""C_OP_Decay"" } ]
                m_Children = [ { m_ChildRef = ""child.vpcf"" } ] }", path => child);
            var s = new ParticleSystem(parent, 1);
            Run(s, 0.3f);
            Assert.That(s.Particles.Count, Is.EqualTo(0));
            Assert.That(s.Children[0].Particles.Count, Is.EqualTo(6));
        }

        [Test]
        public void CreateFromParentParticles_WalksParentsAndUnbindsWhenTheyDie()
        {
            var child = new ParticleSystemDefinition("child.vpcf", @"{ m_nBehaviorVersion = 12 m_flConstantLifespan = 10
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 4 } ]
                m_Initializers = [ { _class = ""C_INIT_CreateFromParentParticles"" } ] }", null);
            var parent = new ParticleSystemDefinition("parent.vpcf", @"{ m_flConstantLifespan = 0.1
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 3 } ]
                m_Initializers = [ { _class = ""C_INIT_CreateWithinSphereTransform"" } ]
                m_Operators = [ { _class = ""C_OP_Decay"" } ]
                m_Children = [ { m_ChildRef = ""child.vpcf"" } ] }", p => child);
            var s = new ParticleSystem(parent, 1);
            s.SetControlPoint(0, ControlPoint.At(new Vector3(100f, 0f, 0f)));
            s.Step(Dt);

            var c = s.Children[0];
            Assert.That(c.Particles.Count, Is.EqualTo(4));
            var indices = c.Particles.Floats(Field.ParentParticleIndex);
            Assert.That(new[] { indices[0], indices[1], indices[2], indices[3] }, Is.EqualTo(new[] { 0f, 1f, 2f, 0f }));
            Assert.That(c.Particles.Floats(Field.ParentParticleId)[3], Is.EqualTo((float)s.ParticleId(0)));
            Assert.That(c.Particles.Vectors(Field.Position)[1].X, Is.EqualTo(100f).Within(0.01f));

            Run(s, 0.3f);
            Assert.That(s.Particles.Count, Is.EqualTo(0));
            Assert.That(c.Particles.Floats(Field.ParentParticleId)[0], Is.EqualTo((float)int.MinValue));
        }

        sealed class FakeObject : IParticleModelObject
        {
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
    }
}
